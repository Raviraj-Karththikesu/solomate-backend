using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SoloMate.Api.ExceptionHandling;
using Xunit;

namespace SoloMate.IntegrationTests;

public sealed class FoundationEndpointsTests : IClassFixture<FoundationApiFactory>
{
    private readonly HttpClient _client;

    public FoundationEndpointsTests(FoundationApiFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpoints_ReturnHealthy(string path)
    {
        using HttpResponseMessage response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Healthy", document.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task SwaggerDocument_IsAvailableInDevelopment()
    {
        using HttpResponseMessage response = await _client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("SoloMate API", document.RootElement.GetProperty("info").GetProperty("title").GetString());
    }

    [Fact]
    public async Task UnexpectedException_DoesNotExposeSensitiveDetails()
    {
        const string sensitiveDetail = "Server=secret;Password=do-not-return;SELECT * FROM InternalTable";
        var context = new DefaultHttpContext();
        context.Request.Path = "/test/unhandled-error";
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        bool handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException(sensitiveDetail),
            CancellationToken.None);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        string responseBody = await reader.ReadToEndAsync();
        using JsonDocument document = JsonDocument.Parse(responseBody);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        Assert.Equal("The server could not process the request.",
            document.RootElement.GetProperty("detail").GetString());
        Assert.DoesNotContain(sensitiveDetail, responseBody, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(InvalidOperationException), responseBody, StringComparison.Ordinal);
    }
}

public sealed class FoundationApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());
    }
}
