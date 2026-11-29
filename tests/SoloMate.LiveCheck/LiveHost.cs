using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SoloMate.LiveCheck;

/// <summary>One live-call outcome. Bodies are never stored; only a redacted snippet on failure.</summary>
internal sealed record CallResult(string Profile, string Name, string Method, string Template, int Status,
    int[] Expected, bool Pass, string? Note);

internal sealed class Resp
{
    public Resp(int status, string body, HttpResponseMessage message)
    {
        Status = status;
        Body = body;
        Headers = message.Headers;
        ContentType = message.Content.Headers.ContentType?.MediaType;
        try { Root = body.Length > 0 ? JsonDocument.Parse(body).RootElement.Clone() : default; }
        catch (JsonException) { Root = default; }
    }

    public int Status { get; }
    public string Body { get; }
    public string? ContentType { get; }
    public HttpResponseHeaders Headers { get; }
    public JsonElement Root { get; }

    public JsonElement Get(params string[] path)
    {
        var direct = Walk(Root, path);
        // ApiResponse<T> envelope: { success, message, data: { ... } }.
        return direct.ValueKind == JsonValueKind.Undefined ? Walk(Walk(Root, ["data"]), path) : direct;
    }

    private static JsonElement Walk(JsonElement e, string[] path)
    {
        foreach (var p in path)
        {
            if (e.ValueKind != JsonValueKind.Object) return default;
            var found = false;
            foreach (var prop in e.EnumerateObject())
                if (string.Equals(prop.Name, p, StringComparison.OrdinalIgnoreCase)) { e = prop.Value; found = true; break; }
            if (!found) return default;
        }
        return e;
    }

    public string Str(params string[] path)
    {
        var e = Get(path);
        return e.ValueKind switch
        {
            JsonValueKind.String => e.GetString()!,
            JsonValueKind.Undefined => throw new InvalidOperationException($"Response field {string.Join('.', path)} missing ({Status})."),
            _ => e.GetRawText()
        };
    }

    public Guid Id(params string[] path) => Guid.Parse(Str(path));
}

/// <summary>
/// The real backend (the build output DLL) started as a child process on a loopback port.
/// Secrets are passed only through this process's environment block and are never printed.
/// </summary>
internal sealed class HostProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly ConcurrentQueue<string> _log = new();
    public int Port { get; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";

    private HostProcess(Process process, int port) { _process = process; Port = port; }

    public static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public static bool PortIsFree(int port)
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException) { return false; }
    }

    public static HostProcess Start(string dotnet, string dll, string root, IReadOnlyDictionary<string, string> env)
    {
        var port = FreePort();
        var info = new ProcessStartInfo(dotnet)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.ArgumentList.Add(dll);
        info.ArgumentList.Add("--urls");
        info.ArgumentList.Add($"http://127.0.0.1:{port}");
        // Never inherit module flags or secrets from the runner's own environment.
        foreach (var key in info.Environment.Keys.ToArray())
            if (key.Contains("__") || key.StartsWith("ASPNETCORE_", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("DOTNET_ENVIRONMENT", StringComparison.OrdinalIgnoreCase))
                info.Environment.Remove(key);
        foreach (var (k, v) in env) info.Environment[k] = v;

        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        var host = new HostProcess(process, port);
        process.OutputDataReceived += (_, e) => host.Append(e.Data);
        process.ErrorDataReceived += (_, e) => host.Append(e.Data);
        if (!process.Start()) throw new InvalidOperationException("Backend process did not start.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return host;
    }

    private void Append(string? line)
    {
        if (line is null) return;
        _log.Enqueue(Redact.Text(line));
        while (_log.Count > 300) _log.TryDequeue(out _);
    }

    public string LogTail(int lines = 40) => string.Join(Environment.NewLine, _log.TakeLast(lines));
    public int Pid => _process.Id;
    public bool HasExited => _process.HasExited;

    public async Task WaitReadyAsync(HttpClient client, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (_process.HasExited)
                throw new InvalidOperationException("Backend exited during startup:" + Environment.NewLine + LogTail());
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                using var r = await client.GetAsync("/api/health", cts.Token);
                if (r.StatusCode == HttpStatusCode.OK) return;
            }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) { }
            await Task.Delay(500);
        }
        throw new TimeoutException("Backend did not become ready:" + Environment.NewLine + LogTail());
    }

    /// <summary>Stops the host and verifies that the loopback port has been released.</summary>
    public async Task<bool> StopAsync()
    {
        if (!_process.HasExited)
        {
            try { _process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        }
        for (var i = 0; i < 40; i++)
        {
            if (PortIsFree(Port)) return true;
            await Task.Delay(250);
        }
        return false;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited) await StopAsync();
        _process.Dispose();
    }
}

internal static partial class Redact
{
    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]*")]
    private static partial Regex Jwt();

    [GeneratedRegex("(\"(?:accessToken|refreshToken|resetToken|token|password|readAllBoundary|nextCursor|cursor)\"\\s*:\\s*\")[^\"]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex SecretField();

    public static string Text(string value) => SecretField().Replace(Jwt().Replace(value, "<jwt>"), "$1<redacted>\"");

    public static string Snippet(string body, int max = 400)
    {
        var text = Text(body.ReplaceLineEndings(" "));
        return text.Length <= max ? text : text[..max] + "...";
    }
}

/// <summary>HTTP client bound to one live host, recording per-operation outcomes and Swagger coverage.</summary>
internal sealed class LiveApi
{
    private readonly HttpClient _client;
    private readonly List<CallResult> _results;
    public string Profile { get; }
    public HashSet<string> SwaggerOperations { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Covered { get; } = new(StringComparer.Ordinal);

    public LiveApi(string profile, HttpClient client, List<CallResult> results)
    {
        Profile = profile;
        _client = client;
        _results = results;
    }

    public static string Key(string method, string template) => method.ToUpperInvariant() + " " + template;

    public async Task LoadSwaggerAsync()
    {
        using var swagger = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        _swaggerRoot = swagger.RootElement.Clone();
        foreach (var path in _swaggerRoot.GetProperty("paths").EnumerateObject())
            foreach (var op in path.Value.EnumerateObject())
                if (op.Name is "get" or "post" or "put" or "patch" or "delete")
                    SwaggerOperations.Add(Key(op.Name, path.Name));
    }

    private JsonElement _swaggerRoot;
    public JsonElement SwaggerRoot => _swaggerRoot;

    /// <summary>Calls one operation. The template must match the Swagger path exactly.</summary>
    public async Task<Resp> CallAt(string name, string method, string template, object?[] args, string? token,
        object? body, params int[] expected)
    {
        var path = Fill(template, args);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is HttpContent content) request.Content = content;
        else if (body is not null) request.Content = JsonContent.Create(body, body.GetType());
        Resp resp;
        try
        {
            using var response = await _client.SendAsync(request);
            resp = new Resp((int)response.StatusCode, await response.Content.ReadAsStringAsync(), response);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            Record(name, method, template, -1, expected, e.GetType().Name);
            throw;
        }

        var pass = expected.Contains(resp.Status);
        Record(name, method, template, resp.Status, expected, pass ? null : Redact.Snippet(resp.Body));
        return resp;
    }

    public Task<Resp> Call(string name, string method, string template, string? token, object? body, params int[] expected) =>
        CallAt(name, method, template, Array.Empty<object?>(), token, body, expected);

    private void Record(string name, string method, string template, int status, int[] expected, string? note)
    {
        var key = Key(method, template);
        var pass = expected.Contains(status);
        if (!SwaggerOperations.Contains(key))
        {
            pass = false;
            note = "operation not in this host's Swagger document; " + note;
        }
        if (pass) Covered.Add(key);
        lock (_results) _results.Add(new CallResult(Profile, name, method.ToUpperInvariant(), template, status, expected, pass, note));
        Console.WriteLine($"  {(pass ? "PASS" : "FAIL")} [{status}] {method.ToUpperInvariant(),-6} {template}  — {name}" +
                          (pass || note is null ? "" : Environment.NewLine + "         " + note));
    }

    /// <summary>Records a non-HTTP assertion (for example a database side effect).</summary>
    public void Assert(bool condition, string name)
    {
        lock (_results) _results.Add(new CallResult(Profile, name, "CHECK", "-", condition ? 1 : 0, [1], condition, null));
        Console.WriteLine($"  {(condition ? "PASS" : "FAIL")} CHECK  {name}");
    }

    private static string Fill(string template, object?[] args)
    {
        var builder = new StringBuilder();
        var index = 0;
        var i = 0;
        while (i < template.Length)
        {
            var c = template[i];
            if (c == '{')
            {
                var end = template.IndexOf('}', i);
                if (index >= args.Length) throw new ArgumentException("Missing route argument for " + template);
                builder.Append(Uri.EscapeDataString(Convert.ToString(args[index++], System.Globalization.CultureInfo.InvariantCulture)!));
                i = end + 1;
                continue;
            }
            if (c == '?') // query strings are passed in the last argument
            {
                builder.Append(template[i..]);
                break;
            }
            builder.Append(c);
            i++;
        }
        var path = builder.ToString();
        if (index < args.Length && args[index] is string query && query.Length > 0)
            path += (path.Contains('?') ? "&" : "?") + query;
        return path;
    }
}
