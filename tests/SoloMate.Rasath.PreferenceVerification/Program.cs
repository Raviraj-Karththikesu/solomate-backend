using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Services;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var owner = Guid.NewGuid();
var fake = new FakePreferenceRepository();
var service = new UserPreferenceService(fake);
var passed = 0;

void Pass(string name)
{
    passed++;
    Console.WriteLine($"PASS {passed:D2}: {name}");
}

async Task ExpectThrows<T>(Func<Task> action, string name)
    where T : Exception
{
    try
    {
        await action();
        throw new Exception($"Expected {typeof(T).Name}: {name}");
    }
    catch (T)
    {
        Pass(name);
    }
}

var validJson = """
{
    "preferredLanguageCode": "en",
    "theme": "Dark",
    "expectedVersion": "2026-11-26T09:24:30.1234567+00:00"
}
""";

var valid = JsonSerializer.Deserialize<UpdateUserPreferenceRequest>(
    validJson, options)!;

if (!valid.ExpectedVersion.HasValue)
    throw new Exception("ExpectedVersion missing after deserialization");

Pass("ExpectedVersion JSON binding");

if (valid.ExpectedVersion.Value.Offset != TimeSpan.Zero ||
    valid.ExpectedVersion.Value.Ticks % 10 != 7)
{
    throw new Exception("ExpectedVersion precision or UTC mismatch");
}

Pass("Seven-digit UTC timestamp preserved");

await ExpectThrows<JsonException>(() =>
{
    JsonSerializer.Deserialize<UpdateUserPreferenceRequest>(
        """{"preferredLanguageCode":"en","theme":"Dark"}""",
        options);

    return Task.CompletedTask;
}, "Missing ExpectedVersion rejected");

var firstCreate = JsonSerializer.Deserialize<UpdateUserPreferenceRequest>(
    """{"preferredLanguageCode":"en","theme":"Dark","expectedVersion":null}""",
    options)!;

if (firstCreate.ExpectedVersion is not null)
    throw new Exception("Null initial version was not preserved");

Pass("Explicit null version accepted for first creation");

await ExpectThrows<JsonException>(() =>
{
    JsonSerializer.Deserialize<UpdateUserPreferenceRequest>(
        """{"preferredLanguageCode":"en","theme":"Dark","expectedVersion":"invalid"}""",
        options);

    return Task.CompletedTask;
}, "Malformed timestamp rejected");

var result = await service.UpdatePreferencesAsync(owner, valid);

if (fake.Writes != 1 ||
    fake.LastExpectedVersion != valid.ExpectedVersion ||
    result.Theme != "Dark")
{
    throw new Exception("Valid preference update delegation failed");
}

Pass("Valid UTC update forwarded to repository");

await service.UpdatePreferencesAsync(owner, firstCreate);

if (fake.Writes != 2 || fake.LastExpectedVersion is not null)
    throw new Exception("Initial creation delegation failed");

Pass("Initial creation request forwarded correctly");

var nonUtc = new UpdateUserPreferenceRequest
{
    PreferredLanguageCode = "en",
    Theme = "Dark",
    ExpectedVersion = new DateTimeOffset(
        2026, 11, 26, 14, 54, 30,
        TimeSpan.FromHours(5.5))
};

await ExpectThrows<ValidationException>(
    () => service.UpdatePreferencesAsync(owner, nonUtc),
    "Non-UTC version rejected");

var invalidTheme = new UpdateUserPreferenceRequest
{
    PreferredLanguageCode = "en",
    Theme = "Purple",
    ExpectedVersion = valid.ExpectedVersion
};

await ExpectThrows<ValidationException>(
    () => service.UpdatePreferencesAsync(owner, invalidTheme),
    "Unsupported theme rejected");

await ExpectThrows<NotFoundException>(
    () => service.UpdatePreferencesAsync(Guid.Empty, valid),
    "Invalid owner rejected");

if (fake.Writes != 2)
    throw new Exception("Invalid operations reached repository");

Console.WriteLine();
Console.WriteLine($"STEP 87H.1: {passed}/10 PASS");
Console.WriteLine("Database operations: NONE");
Console.WriteLine("SQL concurrency: NOT TESTED");

Console.WriteLine("START: SQL verification phase");
await SoloMate.Rasath.PreferenceVerification.SqlVerification.ExecuteAsync();

sealed class FakePreferenceRepository : IUserPreferenceRepository
{
    public int Writes { get; private set; }
    public DateTimeOffset? LastExpectedVersion { get; private set; }

    public Task<bool?> GetHelpingModeEnabledAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => Task.FromResult<bool?>(false);

    public Task<UserPreferenceResponse?> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => Task.FromResult<UserPreferenceResponse?>(null);

    public Task<UserPreferenceResponse?> SavePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        Writes++;
        LastExpectedVersion = request.ExpectedVersion;

        return Task.FromResult<UserPreferenceResponse?>(
            new UserPreferenceResponse
            {
                PreferredLanguageCode = request.PreferredLanguageCode,
                Theme = request.Theme,
                UpdatedAtUtc = request.ExpectedVersion
                    ?? DateTimeOffset.UtcNow
            });
    }
}