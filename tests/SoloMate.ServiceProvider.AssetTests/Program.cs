using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Controllers.ServiceProviders;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;

// Service Provider media/evidence tests (Task 08 FR-PRO-06/09, UC-05, section 09) on a fresh isolated
// LocalDB catalogue. Storage and scanner are in-memory fakes; all files are synthetic byte arrays.
var passed = 0;
var failures = new List<string>();
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    passed++;
    Console.WriteLine("PASS " + name);
}

byte[] Png(int extra = 16) => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.Concat(new byte[extra]).ToArray();
byte[] Pdf() => "%PDF-1.7 synthetic"u8.ToArray();

var connection = await CreateDatabaseAsync();
var storage = new FakeStorage();
var scanner = new FakeScanner();
var policySettings = new Dictionary<string, string?>
{
    // Synthetic test policy only: real thresholds and types await approval (Task 08 section 11).
    ["ServiceProviders:Uploads:MaxMediaBytes"] = "1024", ["ServiceProviders:Uploads:MaxDocumentBytes"] = "2048",
    ["ServiceProviders:Uploads:MediaContentTypes:0"] = "image/png", ["ServiceProviders:Uploads:MediaContentTypes:1"] = "image/jpeg",
    ["ServiceProviders:Uploads:DocumentContentTypes:0"] = "application/pdf",
    ["ServiceProviders:Uploads:DocumentTypes:0"] = "BUSINESS_REGISTRATION",
    ["ServiceProviders:Uploads:MaxMediaPerListing"] = "3", ["ServiceProviders:Uploads:RequireMalwareScan"] = "true"
};

ServiceProvider Build(bool policy = true, bool withStorage = true, bool withScanner = true)
{
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
    if (withStorage) services.AddSingleton<IProviderFileStorage>(storage);
    if (withScanner) services.AddSingleton<IProviderFileScanner>(scanner);
    services.AddServiceProviderModule();
    if (policy) services.AddProviderAssetUploads(new ConfigurationBuilder().AddInMemoryCollection(policySettings).Build());
    return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
}
await using var services = Build();

var category = Guid.NewGuid();
await Db(async db =>
{
    var now = DateTimeOffset.UtcNow;
    db.ServiceCategories.Add(new ServiceCategory { CategoryId = category, Name = "Synthetic tours", Slug = "synthetic-tours", IsActive = true, CreatedAt = now, UpdatedAt = now });
    await db.SaveChangesAsync();
});

async Task Db(Func<AppDbContext, Task> work)
{
    await using var scope = services.CreateAsyncScope();
    await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}
async Task<T> Query<T>(Func<AppDbContext, Task<T>> work)
{
    await using var scope = services.CreateAsyncScope();
    return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

var n = 0;
async Task<(Guid User, Guid Provider, Guid Listing)> SeedProvider(string profileStatus = "Approved", string listingStatus = "Draft",
    bool restricted = false)
{
    var user = new User { FullName = "Synthetic provider", Email = $"provider-{++n}-{Guid.NewGuid():N}@example.invalid", Role = UserRole.ServiceProvider, IsEmailVerified = true, IsActive = true };
    var profile = new ProviderProfile { OwnerUserId = user.UserId, BusinessName = "Synthetic business " + n, Status = profileStatus, UpdatedAt = DateTimeOffset.UtcNow };
    var listing = new ProviderListing { ProviderId = profile.ProviderId, CategoryId = category, ListingType = "TOUR", Title = "Synthetic listing", Status = listingStatus, UpdatedAt = DateTimeOffset.UtcNow };
    await Db(async db =>
    {
        db.Users.Add(user);
        db.ProviderProfiles.Add(profile);
        db.ProviderListings.Add(listing);
        if (restricted)
        {
            var admin = new User { FullName = "Synthetic admin", Email = $"admin-{n}-{Guid.NewGuid():N}@example.invalid", Role = UserRole.SystemAdministrator, IsEmailVerified = true, IsActive = true };
            db.Users.Add(admin);
            db.AccountRestrictions.Add(new AccountRestriction { UserId = user.UserId, AdminUserId = admin.UserId, Reason = "Synthetic", CreatedAt = DateTimeOffset.UtcNow });
        }
        await db.SaveChangesAsync();
    });
    return (user.UserId, profile.ProviderId, listing.ListingId);
}
Task<string> ListingVersion(Guid listing) => Query(async db => Convert.ToBase64String(
    await db.ProviderListings.Where(l => l.ListingId == listing).Select(l => l.RowVersion).SingleAsync()));
Task<string> ProfileVersion(Guid provider) => Query(async db => Convert.ToBase64String(
    await db.ProviderProfiles.Where(p => p.ProviderId == provider).Select(p => p.RowVersion).SingleAsync()));

async Task<string> Fails(Func<Task> call)
{
    try { await call(); return "NONE"; }
    catch (ProviderOperationException e) { return e.Error.ToString(); }
}
async Task<T> Asset<T>(ServiceProvider sp, Func<IProviderAssetService, Task<T>> call)
{
    await using var scope = sp.CreateAsyncScope();
    return await call(scope.ServiceProvider.GetRequiredService<IProviderAssetService>());
}
ProviderUpload File(string name, string type, byte[] bytes) => new(name, type, bytes.Length, new MemoryStream(bytes));

var scenarios = new List<(string, Func<Task>)>();

scenarios.Add(("fail-closed defaults", async () =>
{
    var (user, _, listing) = await SeedProvider();
    var version = await ListingVersion(listing);
    await using (var none = Build(policy: false))
        Check(await Fails(() => Asset(none, s => s.AddListingMediaAsync(user, listing, version, File("a.png", "image/png", Png())))) == "PolicyPending",
            "no approved upload policy -> PolicyPending (409)");
    await using (var noStorage = Build(withStorage: false))
        Check(await Fails(() => Asset(noStorage, s => s.AddListingMediaAsync(user, listing, version, File("a.png", "image/png", Png())))) == "Unavailable",
            "no storage provider -> Unavailable (503)");
    await using (var noScanner = Build(withScanner: false))
        Check(await Fails(() => Asset(noScanner, s => s.AddListingMediaAsync(user, listing, version, File("a.png", "image/png", Png())))) == "PolicyPending",
            "scan required but no scanner -> PolicyPending");
    foreach (var (label, key, value) in new[] { ("unknown content type", "ServiceProviders:Uploads:MediaContentTypes:0", "image/svg+xml"),
                                                ("missing explicit scan decision", "ServiceProviders:Uploads:RequireMalwareScan", null) })
    {
        var copy = new Dictionary<string, string?>(policySettings) { [key] = value };
        try
        {
            var bad = new ServiceCollection();
            bad.AddProviderAssetUploads(new ConfigurationBuilder().AddInMemoryCollection(copy).Build());
            Check(false, "accepted " + label);
        }
        catch (InvalidOperationException e) when (!e.Message.StartsWith("accepted")) { Check(true, "policy rejected: " + label); }
    }
    Check(storage.Objects.Count == 0, "nothing stored by rejected uploads");
}));

Guid ownerUser = Guid.Empty, ownerListing = Guid.Empty, ownerProvider = Guid.Empty;
scenarios.Add(("media upload: validation, ownership, lifecycle, concurrency", async () =>
{
    (ownerUser, ownerProvider, ownerListing) = await SeedProvider();
    var v0 = await ListingVersion(ownerListing);
    var added = await Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, v0, File("photo.png", "image/png", Png())));
    Check(added.Media.SortOrder == 0 && added.Media.MediaType == "image/png" && added.ListingVersion != v0, "valid PNG stored; listing version advances");
    var row = await Query(db => db.ListingMedia.SingleAsync(m => m.MediaId == added.Media.MediaId));
    Check(storage.Objects.ContainsKey(row.StorageKey) && row.StorageKey.StartsWith($"providers/{ownerProvider:N}/listings/") &&
          !JsonSerializer.Serialize(added).Contains(row.StorageKey), "server-generated private key; never returned");

    var stored = storage.Objects.Count;
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, v0, File("b.png", "image/png", Png())))) == "Conflict",
        "stale listing version -> 409");
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("big.png", "image/png", Png(2000))))) == "PayloadTooLarge",
        "oversize file -> 413");
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion,
        new ProviderUpload("lying.png", "image/png", -1, new MemoryStream(Png(2000)))))) == "PayloadTooLarge",
        "size enforced on actual bytes, not the declared length");
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("photo.jpg", "image/jpeg", Png())))) == "UnsupportedMediaType",
        "content that does not match its declared type -> 415");
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("photo.exe", "image/png", Png())))) == "UnsupportedMediaType",
        "disallowed extension -> 415");
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("doc.pdf", "application/pdf", Pdf())))) == "UnsupportedMediaType",
        "PDF is not listing media -> 415");
    scanner.NextVerdict = ProviderFileScanVerdict.Infected;
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("bad.png", "image/png", Png())))) == "InvalidInput",
        "malware rejection");
    scanner.NextVerdict = ProviderFileScanVerdict.Unavailable;
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("c.png", "image/png", Png())))) == "Unavailable",
        "scanner outage -> 503, never accepted unscanned");
    scanner.NextVerdict = ProviderFileScanVerdict.Clean;
    Check(storage.Objects.Count == stored, "no object stored for any rejected upload");

    var (otherUser, _, otherListing) = await SeedProvider();
    var otherVersion = await ListingVersion(otherListing);
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(otherUser, ownerListing, added.ListingVersion, File("x.png", "image/png", Png())))) == "NotFound",
        "another provider's listing -> 404");
    var (_, _, pending) = await SeedProvider(listingStatus: "Rejected");
    var pendingOwner = await Query(db => db.ProviderListings.Where(l => l.ListingId == pending)
        .Select(l => db.ProviderProfiles.Where(p => p.ProviderId == l.ProviderId).Select(p => p.OwnerUserId).Single()).SingleAsync());
    Check(await Fails(() => Asset(services, async s => await s.AddListingMediaAsync(pendingOwner, pending, await ListingVersion(pending), File("x.png", "image/png", Png())))) == "Conflict",
        "rejected listing -> 409");
    var (publishedUser, _, published) = await SeedProvider(listingStatus: "Published");
    await Asset(services, async s => await s.AddListingMediaAsync(publishedUser, published, await ListingVersion(published), File("x.png", "image/png", Png())));
    Check(await Query(db => db.ProviderListings.Where(l => l.ListingId == published).Select(l => l.Status).SingleAsync()) == "PendingReview",
        "a new photo sends a published listing back to review");
    var (draftProfileUser, _, draftProfileListing) = await SeedProvider(profileStatus: "Draft");
    Check(await Fails(() => Asset(services, async s => await s.AddListingMediaAsync(draftProfileUser, draftProfileListing, await ListingVersion(draftProfileListing), File("x.png", "image/png", Png())))) == "Conflict",
        "provider not Approved -> 409");
    var (restrictedUser, _, restrictedListing) = await SeedProvider(restricted: true);
    Check(await Fails(() => Asset(services, async s => await s.AddListingMediaAsync(restrictedUser, restrictedListing, await ListingVersion(restrictedListing), File("x.png", "image/png", Png())))) == "Forbidden",
        "restricted account -> 403");
    _ = otherVersion;

    var second = await Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, added.ListingVersion, File("two.jpg", "image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2 })));
    var third = await Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, second.ListingVersion, File("three.png", "image/png", Png())));
    Check(second.Media.SortOrder == 1 && third.Media.SortOrder == 2, "sort order appended");
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(ownerUser, ownerListing, third.ListingVersion, File("four.png", "image/png", Png())))) == "Conflict",
        "media-per-listing limit -> 409");

    var list = await Query(async db =>
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IProviderMediaService>().GetOwnListingMediaAsync(ownerUser, ownerListing);
    });
    Check(list.Count == 3, "owner reads media metadata");
}));

scenarios.Add(("commit failure cleans up the stored object", async () =>
{
    var (user, _, listing) = await SeedProvider();
    var version = await ListingVersion(listing);
    var before = storage.Objects.Count;
    // A concurrent edit lands after the pre-check but before the metadata commit.
    storage.OnPut = async () => await Db(db => db.ProviderListings.Where(l => l.ListingId == listing)
        .ExecuteUpdateAsync(s => s.SetProperty(l => l.UpdatedAt, DateTimeOffset.UtcNow.AddSeconds(1))));
    Check(await Fails(() => Asset(services, s => s.AddListingMediaAsync(user, listing, version, File("race.png", "image/png", Png())))) == "Conflict",
        "concurrent change between store and commit -> 409");
    storage.OnPut = null;
    Check(storage.Objects.Count == before && storage.Deleted.Count >= 1, "orphaned object deleted after the failed commit");
    Check(await Query(db => db.ListingMedia.CountAsync(m => m.ListingId == listing)) == 0, "no metadata committed");
}));

scenarios.Add(("media removal", async () =>
{
    var media = await Query(db => db.ListingMedia.Where(m => m.ListingId == ownerListing).OrderBy(m => m.SortOrder).FirstAsync());
    var version = await ListingVersion(ownerListing);
    var (otherUser, _, _) = await SeedProvider();
    Check(await Fails(() => Asset(services, s => s.RemoveListingMediaAsync(otherUser, ownerListing, media.MediaId, version))) == "NotFound",
        "another provider cannot remove it");
    Check(await Fails(() => Asset(services, s => s.RemoveListingMediaAsync(ownerUser, ownerListing, media.MediaId, "AAAAAAAAAAE="))) == "Conflict",
        "stale version -> 409");
    Check(storage.Objects.ContainsKey(media.StorageKey), "object kept when removal is rejected");
    var removed = await Asset(services, s => s.RemoveListingMediaAsync(ownerUser, ownerListing, media.MediaId, version));
    Check(removed.ListingVersion != version && !await Query(db => db.ListingMedia.AnyAsync(m => m.MediaId == media.MediaId)) &&
          !storage.Objects.ContainsKey(media.StorageKey), "row removed, version advanced, object deleted after commit");
    Check(await Fails(() => Asset(services, s => s.RemoveListingMediaAsync(ownerUser, ownerListing, media.MediaId, removed.ListingVersion))) == "NotFound",
        "removing again -> 404");
}));

scenarios.Add(("verification evidence upload", async () =>
{
    var (user, provider, _) = await SeedProvider(profileStatus: "Draft");
    var version = await ProfileVersion(provider);
    Check(await Fails(() => Asset(services, s => s.AddDocumentAsync(user, version, "PASSPORT_SCAN", null, File("d.pdf", "application/pdf", Pdf())))) == "InvalidInput",
        "unapproved document type rejected");
    Check(await Fails(() => Asset(services, s => s.AddDocumentAsync(user, version, "BUSINESS_REGISTRATION", DateTimeOffset.UtcNow.AddDays(-1), File("d.pdf", "application/pdf", Pdf())))) == "InvalidInput",
        "past expiry rejected");
    Check(await Fails(() => Asset(services, s => s.AddDocumentAsync(user, version, "BUSINESS_REGISTRATION", null, File("d.png", "image/png", Png())))) == "UnsupportedMediaType",
        "image is not an allowed evidence type -> 415");
    var result = await Asset(services, s => s.AddDocumentAsync(user, version, "BUSINESS_REGISTRATION", DateTimeOffset.UtcNow.AddYears(1), File("reg.pdf", "application/pdf", Pdf())));
    Check(result.ProfileVersion != version && result.Document.DocumentType == "BUSINESS_REGISTRATION" && result.Document.ExpiresAt is not null,
        "evidence stored; profile version advances");
    var key = await Query(db => db.ProviderDocuments.Where(d => d.DocumentId == result.Document.DocumentId).Select(d => d.StorageKey).SingleAsync());
    Check(key.StartsWith($"providers/{provider:N}/documents/") && !JsonSerializer.Serialize(result).Contains(key), "storage key private");
    var docs = await Query(async db =>
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IProviderDocumentService>().GetOwnDocumentsAsync(user);
    });
    Check(docs.Count == 1 && docs[0].DocumentId == result.Document.DocumentId, "owner reads evidence metadata only");
    var (approvedUser, approvedProvider, _) = await SeedProvider(profileStatus: "Approved");
    Check(await Fails(() => Asset(services, async s => await s.AddDocumentAsync(approvedUser, await ProfileVersion(approvedProvider), "BUSINESS_REGISTRATION", null, File("d.pdf", "application/pdf", Pdf())))) == "Conflict",
        "non-editable profile (Approved) -> 409");
}));

scenarios.Add(("HTTP: multipart, roles, status codes, Swagger", async () =>
{
    var key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
    builder.Services.AddSingleton<IProviderFileStorage>(storage);
    builder.Services.AddSingleton<IProviderFileScanner>(scanner);
    builder.Services.AddServiceProviderModule();
    builder.Services.AddProviderAssetUploads(new ConfigurationBuilder().AddInMemoryCollection(policySettings).Build());
    builder.Services.AddControllers().ConfigureApplicationPartManager(m =>
    {
        m.ApplicationParts.Clear();
        m.ApplicationParts.Add(new AssemblyPart(typeof(ProviderAssetsController).Assembly));
        m.FeatureProviders.Add(new DevelopmentProviderControllers());
    });
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = "asset-tests", ValidAudience = "asset-tests", IssuerSigningKey = key, NameClaimType = "sub", RoleClaimType = "role"
        };
    });
    builder.Services.AddAuthorization();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    await using var app = builder.Build();
    app.UseSwagger();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    await app.StartAsync();
    using var client = new HttpClient { BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()) };
    string Token(Guid user, string role) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "asset-tests", Audience = "asset-tests", Expires = DateTime.UtcNow.AddMinutes(10),
        Claims = new Dictionary<string, object> { ["sub"] = user.ToString("D"), ["role"] = role },
        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
    });
    MultipartFormDataContent Form(string name, string type, byte[] bytes, string version)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(file, "File", name);
        form.Add(new StringContent(version), "ExpectedVersion");
        return form;
    }

    var (user, _, listing) = await SeedProvider();
    var path = $"/api/v1/provider/listings/{listing}/media";
    var anonymous = await client.PostAsync(path, Form("a.png", "image/png", Png(), await ListingVersion(listing)));
    Check(anonymous.StatusCode == HttpStatusCode.Unauthorized, "HTTP anonymous upload -> 401");
    using (var wrong = new HttpRequestMessage(HttpMethod.Post, path) { Content = Form("a.png", "image/png", Png(), await ListingVersion(listing)) })
    {
        wrong.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user, "TRAVELER"));
        Check((await client.SendAsync(wrong)).StatusCode == HttpStatusCode.Forbidden, "HTTP traveler role -> 403");
    }
    async Task<HttpResponseMessage> Upload(string name, string type, byte[] bytes)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = Form(name, type, bytes, await ListingVersion(listing)) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user, "SERVICE_PROVIDER"));
        return await client.SendAsync(request);
    }
    var ok = await Upload("a.png", "image/png", Png());
    Check(ok.StatusCode == HttpStatusCode.Created && !(await ok.Content.ReadAsStringAsync()).Contains("providers/"), "HTTP upload -> 201 without storage key");
    var tooBig = await Upload("big.png", "image/png", Png(5000));
    Check(tooBig.StatusCode == HttpStatusCode.RequestEntityTooLarge && tooBig.Content.Headers.ContentType?.MediaType == "application/problem+json",
        "HTTP oversize -> 413 problem+json");
    Check((await Upload("a.gif", "image/gif", "GIF89a"u8.ToArray())).StatusCode == HttpStatusCode.UnsupportedMediaType, "HTTP disallowed type -> 415");

    using (var get = new HttpRequestMessage(HttpMethod.Get, path))
    {
        get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(user, "SERVICE_PROVIDER"));
        var body = await (await client.SendAsync(get)).Content.ReadAsStringAsync();
        Check(body.Contains("image/png") && !body.Contains("storageKey", StringComparison.OrdinalIgnoreCase), "HTTP media list exposes metadata only");
    }
    using var swagger = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
    var paths = swagger.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToHashSet();
    foreach (var p in new[] { "/api/v1/provider/documents", "/api/v1/provider/listings/{listingId}/media", "/api/v1/provider/listings/{listingId}/media/{mediaId}" })
        Check(paths.Contains(p), "Swagger documents " + p);
    Check(paths.Contains("/api/v1/provider/me") && paths.Contains("/api/v1/provider/listings"), "existing provider routes still registered");
    await app.StopAsync();
}));

foreach (var (name, run) in scenarios)
{
    try { await run(); }
    catch (Exception e) { failures.Add(name); Console.WriteLine($"FAIL [{name}] {e.GetType().Name}: {e.Message}"); }
}
Console.WriteLine($"Service Provider asset results: {passed} checks passed; {failures.Count} scenario(s) failed of {scenarios.Count}");
Console.WriteLine("Database: isolated LocalDB catalogue | Storage/scanner: in-memory fakes | Real files: NONE");
return failures.Count == 0 ? 0 : 1;

static async Task<string> CreateDatabaseAsync()
{
    var name = "SoloMate_ProviderAssets_Test_" + Guid.NewGuid().ToString("N");
    var builder = new SqlConnectionStringBuilder
    {
        DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = "master", IntegratedSecurity = true, Pooling = false,
        TrustServerCertificate = true, ConnectRetryCount = 0
    };
    await using (var master = new SqlConnection(builder.ConnectionString))
    {
        await master.OpenAsync();
        using var command = master.CreateCommand();
        command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
        if (!Equals(await command.ExecuteScalarAsync(), 1)) throw new InvalidOperationException("LocalDB required.");
        command.CommandText = $"CREATE DATABASE [{name}]";
        await command.ExecuteNonQueryAsync();
    }
    builder.InitialCatalog = name;
    await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(builder.ConnectionString).Options);
    await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    Console.WriteLine($"Created isolated database {name}");
    return builder.ConnectionString;
}

internal sealed class FakeStorage : IProviderFileStorage
{
    public Dictionary<string, byte[]> Objects { get; } = new();
    public List<string> Deleted { get; } = new();
    public Func<Task>? OnPut { get; set; }
    public bool IsConfigured => true;
    public async Task PutAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken)
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        Objects[storageKey] = copy.ToArray();
        if (OnPut is not null) await OnPut();
    }
    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        Objects.Remove(storageKey);
        Deleted.Add(storageKey);
        return Task.CompletedTask;
    }
}

internal sealed class FakeScanner : IProviderFileScanner
{
    public ProviderFileScanVerdict NextVerdict { get; set; } = ProviderFileScanVerdict.Clean;
    public bool IsConfigured => true;
    public Task<ProviderFileScanVerdict> ScanAsync(Stream content, CancellationToken cancellationToken) => Task.FromResult(NextVerdict);
}
