using System;
using System.Linq;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class MessagePayloadValidator
{
    public static void ValidateSendMessage(
        Guid currentUserId,
        SendMessageRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.ConnectionId, nameof(request.ConnectionId));

        ConnectMeValidator.ValidateId(
            request.ClientMessageId, nameof(request.ClientMessageId));

        if (request.ReplyToMessageId.HasValue)
        {
            ConnectMeValidator.ValidateId(
                request.ReplyToMessageId,
                nameof(request.ReplyToMessageId));
        }

        if (request.AttachmentIds == null)
        {
            throw new ValidationException(
                "Attachment list cannot be null.");
        }

        if (request.AttachmentIds.Any(id => id == Guid.Empty))
        {
            throw new ValidationException(
                "Invalid attachment identifier.");
        }

        if (request.AttachmentIds.Distinct().Count()
            != request.AttachmentIds.Count)
        {
            throw new ValidationException(
                "Duplicate attachments are not allowed.");
        }

        switch (request.Kind)
        {
            case "Text":
                ConnectMeValidator.ValidateMessageText(
                    request.Text);

                ValidateUnusedPayload(request, false, false, false);
                break;

            case "Image":
            case "Pdf":
                ValidateAttachments(request);
                ValidateUnusedPayload(request, true, false, false);
                ValidateOptionalText(request.Text);
                break;

            case "Location":
                ValidateLocation(request.Location);
                ValidateUnusedPayload(request, false, true, false);
                ValidateOptionalText(request.Text);
                break;

            case "Contact":
                ValidateContact(request.Contact);
                ValidateUnusedPayload(request, false, false, true);
                ValidateOptionalText(request.Text);
                break;

            case "TripShare":
                ConnectMeValidator.ValidateId(
                    request.TripId, nameof(request.TripId));
                ValidateUnusedPayload(request, false, false, false);
                ValidateOptionalText(request.Text);
                break;

            default:
                throw new ValidationException(
                    "Unsupported message kind.");
        }
    }

    private static void ValidateAttachments(
        SendMessageRequestDto request)
    {
        if (request.AttachmentIds.Count == 0)
        {
            throw new ValidationException(
                "At least one attachment is required.");
        }
    }

    private static void ValidateLocation(
        LocationPayloadDto? location)
    {
        if (location == null ||
            !location.Latitude.HasValue ||
            !location.Longitude.HasValue)
        {
            throw new ValidationException(
                "Location coordinates are required.");
        }

        double latitude = location.Latitude.Value;
        double longitude = location.Longitude.Value;

        if (!double.IsFinite(latitude) ||
            latitude < -90 || latitude > 90)
        {
            throw new ValidationException(
                "Invalid latitude.");
        }

        if (!double.IsFinite(longitude) ||
            longitude < -180 || longitude > 180)
        {
            throw new ValidationException(
                "Invalid longitude.");
        }

        if (location.Label?.Length > 100)
        {
            throw new ValidationException(
                "Location label is too long.");
        }
    }

    private static void ValidateContact(
        ContactPayloadDto? contact)
    {
        if (contact == null ||
            string.IsNullOrWhiteSpace(contact.DisplayName) ||
            string.IsNullOrWhiteSpace(contact.PhoneNumber))
        {
            throw new ValidationException(
                "Contact name and phone number are required.");
        }

        if (contact.DisplayName.Length > 100 ||
            contact.PhoneNumber.Length > 32)
        {
            throw new ValidationException(
                "Contact details exceed the allowed length.");
        }
    }

    private static void ValidateOptionalText(string? text)
    {
        if (text?.Length > 2000)
        {
            throw new ValidationException(
                "Message text cannot exceed 2000 characters.");
        }
    }

    private static void ValidateUnusedPayload(
        SendMessageRequestDto request,
        bool allowAttachments,
        bool allowLocation,
        bool allowContact)
    {
        if ((!allowAttachments &&
             request.AttachmentIds.Count > 0) ||
            (!allowLocation && request.Location != null) ||
            (!allowContact && request.Contact != null) ||
            (request.TripId != null && request.Kind != "TripShare"))
        {
            throw new ValidationException(
                "Payload does not match the message kind.");
        }
    }
}