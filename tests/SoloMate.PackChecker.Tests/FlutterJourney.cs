using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Solo_Mate_backend.Models;

internal static class FlutterJourney
{
    public static async Task Run(string checkout, string connection, User traveler, Guid family)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var now = DateTimeOffset.UtcNow;
        using var cert = request.CreateSelfSigned(now.AddMinutes(-5), now.AddHours(1));
        var temp = Directory.CreateTempSubdirectory("pack-test-");
        try
        {
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var pfx = Path.Combine(temp.FullName, "fixture.pfx");
            await File.WriteAllBytesAsync(pfx, cert.Export(X509ContentType.Pfx, password));
            using var api = await TestApi.Start(connection, true, pfx, password);
            api.SignIn(traveler, family, DateTime.UtcNow);
            var command = new ProcessStartInfo("cmd.exe")
            {
                WorkingDirectory = Path.GetFullPath(checkout),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                Arguments = "/d /c flutter test --no-pub --reporter expanded test/live/pack_checker_live.dart"
            };
            command.Environment["PACK_TEST_ORIGIN"] = api.Client.BaseAddress!.GetLeftPart(UriPartial.Authority);
            command.Environment["PACK_TEST_CERT"] = cert.ExportCertificatePem();
            command.Environment["PACK_TEST_TRAVELER"] = traveler.UserId.ToString();
            command.Environment["PACK_TEST_TOKEN"] = api.Client.DefaultRequestHeaders.Authorization!.Parameter;
            using var child = Process.Start(command) ?? throw new InvalidOperationException("Flutter did not start.");
            child.OutputDataReceived += (_, e) => { if (e.Data != null) Console.WriteLine(e.Data); };
            child.ErrorDataReceived += (_, e) => { if (e.Data != null) Console.Error.WriteLine(e.Data); };
            child.BeginOutputReadLine();
            child.BeginErrorReadLine();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            try { await child.WaitForExitAsync(timeout.Token); }
            finally { if (!child.HasExited) child.Kill(entireProcessTree: true); }
            if (child.ExitCode != 0) throw new InvalidOperationException("Flutter live journey failed.");
        }
        finally { temp.Delete(recursive: true); }
    }
}
