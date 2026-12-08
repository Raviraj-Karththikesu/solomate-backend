using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Controllers;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Authentication;

internal sealed class TestApi : IDisposable
{
    private readonly Process process;
    public HttpClient Client { get; }
    private readonly byte[] key;
    private TestApi(Process process, Uri uri, byte[] key)
    {
        this.process = process;
        this.key = key;
        Client = new HttpClient { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(25) };
    }

    public static async Task<TestApi> Start(string connection, bool enable, string? certificate = null, string? password = null)
    {
        var key = RandomNumberGenerator.GetBytes(48);
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(typeof(PackCheckerController).Assembly.Location);
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add(certificate == null ? "http://127.0.0.1:0" : "https://127.0.0.1:0");
        if (certificate != null)
        {
            start.Environment["Kestrel__Certificates__Default__Path"] = certificate;
            start.Environment["Kestrel__Certificates__Default__Password"] = password;
        }
        start.Environment["ASPNETCORE_ENVIRONMENT"] = start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["ConnectionStrings__SoloMate"] = connection;
        start.Environment["Jwt__Enabled"] = "true";
        start.Environment["Jwt__Issuer"] = "packing-fixture";
        start.Environment["Jwt__Audience"] = "packing-tests";
        start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(key);
        start.Environment["PackChecker__Enabled"] = enable.ToString();
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        var address = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var p = new Process { StartInfo = start, EnableRaisingEvents = true };
        p.Exited += (_, _) => address.TrySetException(new InvalidOperationException("Test API exited before startup."));
        p.OutputDataReceived += (_, e) =>
        {
            const string prefix = "Now listening on: ";
            if (e.Data?.IndexOf(prefix, StringComparison.Ordinal) is >= 0 and var index)
                address.TrySetResult(new Uri(e.Data[(index + prefix.Length)..].Trim()));
        };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        try { return new TestApi(p, await address.Task.WaitAsync(TimeSpan.FromSeconds(40)), key); }
        catch { Stop(p); throw; }
    }

    public void SignIn(User user, Guid family, DateTime now)
    {
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "packing-fixture", Audience = "packing-tests", IssuedAt = now, NotBefore = now,
            Expires = now.AddMinutes(5), SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string,object> { ["sub"] = user.UserId.ToString(), ["sid"] = family.ToString(),
                ["jti"] = Guid.NewGuid().ToString(), ["role"] = user.Role == UserRole.Traveler ? "TRAVELER" : "SYSTEM_ADMINISTRATOR" }
        });
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static void Stop(Process p)
    {
        if (!p.HasExited) { p.Kill(entireProcessTree: true); p.WaitForExit(); }
        p.Dispose();
    }
    public void Dispose() { Client.Dispose(); Stop(process); }
}
