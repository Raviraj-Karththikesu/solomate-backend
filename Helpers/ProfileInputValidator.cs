using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Helpers;

public static class ProfileInputValidator
{
    private static readonly Regex LanguagePattern = new(
        @"\A[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*\z",
        RegexOptions.CultureInvariant);

    private static readonly Regex PhonePattern = new(
        @"\A(?:\+[1-9][0-9]{1,14}|[0-9]+)\z",
        RegexOptions.CultureInvariant);

    // Profile validation

    public static IReadOnlyList<ValidationResult> Validate(
        UpdateProfileRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (!TryDecodeRowVersion(request.RowVersion, out _))
        {
            AddError(
                errors,
                nameof(request.RowVersion),
                "RowVersion must be a valid Base64-encoded 8-byte value.");
        }

        if (request.Languages is not null)
        {
            var seen = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var language in request.Languages)
            {
                if (!IsLanguageCodeValid(language))
                {
                    AddError(
                        errors,
                        nameof(request.Languages),
                        "One or more language codes are invalid.");

                    break;
                }

                if (!seen.Add(language))
                {
                    AddError(
                        errors,
                        nameof(request.Languages),
                        "Duplicate language codes are not allowed.");

                    break;
                }
            }
        }

        return errors.AsReadOnly();
    }

    // Travel interest validation

    public static IReadOnlyList<ValidationResult> Validate(
        UpdateTravelInterestsRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.InterestIds is not null)
        {
            if (request.InterestIds.Contains(Guid.Empty))
            {
                AddError(
                    errors,
                    nameof(request.InterestIds),
                    "Interest identifiers cannot be empty.");
            }

            if (request.InterestIds.Distinct().Count()
                != request.InterestIds.Count)
            {
                AddError(
                    errors,
                    nameof(request.InterestIds),
                    "Duplicate interest identifiers are not allowed.");
            }
        }

        return errors.AsReadOnly();
    }

    // Application preference validation

    public static IReadOnlyList<ValidationResult> Validate(
        UpdateUserPreferenceRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (!IsLanguageCodeValid(
            request.PreferredLanguageCode))
        {
            AddError(
                errors,
                nameof(request.PreferredLanguageCode),
                "Preferred language code is invalid.");
        }

        return errors.AsReadOnly();
    }

    // Create emergency contact validation

    public static IReadOnlyList<ValidationResult> Validate(
        CreateEmergencyContactRequest request)
    {
        var errors = ValidateAnnotations(request);

        ValidatePhoneNumber(
            request.PhoneNumber,
            nameof(request.PhoneNumber),
            errors);

        return errors.AsReadOnly();
    }

    // Update emergency contact validation

    public static IReadOnlyList<ValidationResult> Validate(
        UpdateEmergencyContactRequest request)
    {
        var errors = ValidateAnnotations(request);

        ValidatePhoneNumber(
            request.PhoneNumber,
            nameof(request.PhoneNumber),
            errors);

        return errors.AsReadOnly();
    }

    // Remove profile photo validation

    public static IReadOnlyList<ValidationResult> Validate(
        RemoveProfilePhotoRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (!TryDecodeRowVersion(request.RowVersion, out _))
        {
            AddError(
                errors,
                nameof(request.RowVersion),
                "Invalid profile RowVersion.");
        }

        return errors.AsReadOnly();
    }

    // SQL Server rowversion decoding

    public static bool TryDecodeRowVersion(
        string? value,
        out byte[] rowVersion)
    {
        rowVersion = Array.Empty<byte>();

        if (string.IsNullOrWhiteSpace(value) ||
            value.Length != 12)
        {
            return false;
        }

        Span<byte> buffer = stackalloc byte[8];

        if (!Convert.TryFromBase64String(
                value,
                buffer,
                out var bytesWritten) ||
            bytesWritten != 8)
        {
            return false;
        }

        if (Convert.ToBase64String(buffer) != value)
        {
            return false;
        }

        rowVersion = buffer.ToArray();

        return true;
    }

    private static bool IsLanguageCodeValid(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Length <= 35
            && LanguagePattern.IsMatch(value);
    }

    private static void ValidatePhoneNumber(
        string? phoneNumber,
        string memberName,
        List<ValidationResult> errors)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            return;
        }

        if (phoneNumber.Length > 20 ||
            !PhonePattern.IsMatch(phoneNumber))
        {
            AddError(
                errors,
                memberName,
                "Enter a valid national or international phone number format.");
        }
    }

    private static List<ValidationResult> ValidateAnnotations(
        object request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new List<ValidationResult>();

        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            errors,
            validateAllProperties: true);

        return errors;
    }

    private static void AddError(
        List<ValidationResult> errors,
        string memberName,
        string message)
    {
        errors.Add(
            new ValidationResult(
                message,
                new[] { memberName }));
    }
}
