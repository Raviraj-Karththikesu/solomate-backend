using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

internal sealed class SignalRProbe : IAsyncDisposable
{
    private readonly ClientWebSocket socket = new();

    private readonly CancellationTokenSource lifetime = new();

    private readonly Channel<JsonElement> frames =
        Channel.CreateUnbounded<JsonElement>();

    private Task? reader;

    private int invocationSequence;

    public int RefreshCount { get; private set; }

    public bool PayloadSafe { get; private set; } = true;

    public static async Task<SignalRProbe> ConnectAsync(
        string baseUrl,
        string token)
    {
        var probe = new SignalRProbe();

        try
        {
            probe.socket.Options.SetRequestHeader(
                "Authorization",
                "Bearer " + token);

            var uri = new UriBuilder(baseUrl)
            {
                Scheme = "ws",
                Path = "/hubs/chat"
            };

            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));

            await probe.socket.ConnectAsync(
                uri.Uri, timeout.Token);

            probe.reader = probe.ReadLoopAsync();

            await probe.SendAsync(
                JsonSerializer.Serialize(new
                {
                    protocol = "json",
                    version = 1
                }),
                timeout.Token);

            JsonElement handshake =
                await probe.frames.Reader.ReadAsync(
                    timeout.Token);

            if (handshake.ValueKind != JsonValueKind.Object ||
                handshake.EnumerateObject().Any())
            {
                throw new InvalidOperationException(
                    "SignalR protocol handshake failed.");
            }

            return probe;
        }
        catch
        {
            await probe.DisposeAsync();
            throw;
        }
    }

    private async Task ReadLoopAsync()
    {
        try
        {
            byte[] buffer = new byte[8192];

            var pending = new List<byte>();

            while (!lifetime.IsCancellationRequested)
            {
                var result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    lifetime.Token);

                if (result.MessageType ==
                    WebSocketMessageType.Close)
                {
                    break;
                }

                for (int i = 0; i < result.Count; i++)
                {
                    if (buffer[i] == 0x1e)
                    {
                        if (pending.Count == 0)
                            continue;

                        using var json =
                            JsonDocument.Parse(
                                pending.ToArray());

                        var frame =
                            json.RootElement.Clone();

                        pending.Clear();

                        if (frame.TryGetProperty(
                                "type", out var type) &&
                            type.GetInt32() == 6)
                        {
                            continue;
                        }

                        await frames.Writer.WriteAsync(
                            frame, lifetime.Token);
                    }
                    else
                    {
                        pending.Add(buffer[i]);

                        if (pending.Count > 1024 * 1024)
                        {
                            throw new InvalidOperationException(
                                "SignalR test frame too large.");
                        }
                    }
                }
            }

            frames.Writer.TryComplete();
        }
        catch (Exception ex)
        {
            frames.Writer.TryComplete(ex);
        }
    }

    private async Task SendAsync(
        string json,
        CancellationToken ct)
    {
        byte[] bytes =
            Encoding.UTF8.GetBytes(json + "\u001e");

        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            true,
            ct);
    }

    private bool HandleEvent(JsonElement frame)
    {
        if (!frame.TryGetProperty(
                "type", out var type) ||
            type.GetInt32() != 1)
        {
            return false;
        }

        bool refresh =
            frame.TryGetProperty(
                "target", out var target) &&
            target.GetString() ==
                "ConnectMeRefreshRequired";

        bool safe =
            refresh &&
            frame.TryGetProperty(
                "arguments", out var args) &&
            args.ValueKind ==
                JsonValueKind.Array &&
            args.GetArrayLength() == 0;

        if (!safe)
            PayloadSafe = false;

        if (refresh)
            RefreshCount++;

        return refresh;
    }

    public async Task<JsonElement> InvokeAsync(
        string method,
        Guid conversationId)
    {
        string invocationId =
            (++invocationSequence).ToString(
                System.Globalization.CultureInfo.InvariantCulture);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

        await SendAsync(
            JsonSerializer.Serialize(new
            {
                type = 1,
                invocationId,
                target = method,
                arguments = new[] { conversationId }
            }),
            timeout.Token);

        while (true)
        {
            var frame =
                await frames.Reader.ReadAsync(
                    timeout.Token);

            if (HandleEvent(frame))
                continue;

            if (frame.TryGetProperty(
                    "type", out var type) &&
                type.GetInt32() == 7)
            {
                throw new InvalidOperationException(
                    "SignalR server closed connection.");
            }

            if (type.ValueKind ==
                    JsonValueKind.Number &&
                type.GetInt32() == 3 &&
                frame.TryGetProperty(
                    "invocationId", out var id) &&
                id.GetString() == invocationId)
            {
                return frame;
            }
        }
    }

    public async Task<bool> JoinAsync(Guid conversationId)
    {
        return !(await InvokeAsync(
            "JoinConversation", conversationId))
            .TryGetProperty("error", out _);
    }

    public async Task<bool> VerifyAsync(Guid conversationId)
    {
        var result = await InvokeAsync(
            "VerifyConversation", conversationId);

        return result.TryGetProperty(
                   "result", out var value) &&
               value.ValueKind == JsonValueKind.True;
    }

    public async Task<bool> LeaveAsync(Guid conversationId)
    {
        return !(await InvokeAsync(
            "LeaveConversation", conversationId))
            .TryGetProperty("error", out _);
    }

    public async Task<bool> WaitForRefreshAsync(
        int previousCount,
        int milliseconds = 6000)
    {
        if (RefreshCount > previousCount)
            return true;

        using var timeout =
            new CancellationTokenSource(milliseconds);

        try
        {
            while (true)
            {
                var frame =
                    await frames.Reader.ReadAsync(
                        timeout.Token);

                HandleEvent(frame);

                if (RefreshCount > previousCount)
                    return true;

                if (frame.TryGetProperty(
                        "type", out var type) &&
                    type.GetInt32() == 7)
                {
                    throw new InvalidOperationException(
                        "SignalR connection closed unexpectedly.");
                }
            }
        }
        catch (OperationCanceledException)
            when (timeout.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task DrainAsync()
    {
        while (true)
        {
            int before = RefreshCount;

            bool received =
                await WaitForRefreshAsync(before, 250);

            if (!received)
                return;
        }
    }

    public async ValueTask DisposeAsync()
    {
        lifetime.Cancel();

        socket.Abort();
        socket.Dispose();

        if (reader is not null)
        {
            try
            {
                await reader;
            }
            catch
            {
            }
        }

        lifetime.Dispose();
    }
}