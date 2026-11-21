using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Security;

public sealed class NotificationBoundaryService
    : INotificationBoundaryService
{
    private readonly IDataProtector _boundaryProtector;
    private readonly IDataProtector _cursorProtector;

    private static readonly TimeSpan BoundaryLifetime =
        TimeSpan.FromDays(7);

    // Proposed paging cursor lifetime.
    // Confirm during centralized integration.
    private static readonly TimeSpan CursorLifetime =
        TimeSpan.FromDays(1);

    private const int MaximumTokenLength = 8192;

    public NotificationBoundaryService(
        IDataProtectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        _boundaryProtector = provider.CreateProtector(
            "SoloMate.Notifications.ReadAllBoundary.v1");

        _cursorProtector = provider.CreateProtector(
            "SoloMate.Notifications.PagingCursor.v1");
    }

    // =====================================
    // CREATE READ-ALL BOUNDARY
    // =====================================

    public string CreateReadAllBoundary(
        NotificationReadBoundaryDto boundary)
    {
        ArgumentNullException.ThrowIfNull(boundary);

        NotificationReadValidator.ValidateVerifiedBoundary(
            boundary.UserId,
            boundary,
            boundary.IssuedAt);

        return _boundaryProtector.Protect(
            JsonSerializer.Serialize(boundary));
    }

    // =====================================
    // VALIDATE READ-ALL BOUNDARY
    // =====================================

    public NotificationReadBoundaryDto ValidateReadAllBoundary(
        Guid userId,
        string token,
        DateTime utcNow)
    {
        NotificationValidator.ValidateId(
            userId, nameof(userId));

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        var boundary =
            Unprotect<NotificationReadBoundaryDto>(
                _boundaryProtector,
                token);

        NotificationValidator.ValidateId(
            boundary.UserId,
            "BoundaryUserId");

        // Do not disclose another user's resource.
        if (boundary.UserId != userId)
        {
            throw new NotFoundException(
                "Notification boundary not found.");
        }

        NotificationValidator.ValidateId(
            boundary.BoundaryNotificationId,
            "BoundaryNotificationId");

        NotificationValidator.ValidateUtc(
            boundary.BoundaryCreatedAt,
            "BoundaryCreatedAt");

        NotificationValidator.ValidateUtc(
            boundary.IssuedAt,
            "IssuedAt");

        NotificationValidator.ValidateUtc(
            boundary.ExpiresAt,
            "ExpiresAt");

        if (boundary.BoundaryCreatedAt >
                boundary.IssuedAt ||
            boundary.IssuedAt > utcNow ||
            boundary.ExpiresAt <= boundary.IssuedAt ||
            boundary.ExpiresAt - boundary.IssuedAt >
                BoundaryLifetime)
        {
            throw new ValidationException(
                "Invalid notification boundary.");
        }

        if (utcNow >= boundary.ExpiresAt)
        {
            throw new NotificationBoundaryExpiredException();
        }

        NotificationReadValidator.ValidateVerifiedBoundary(
            userId,
            boundary,
            utcNow);

        return boundary;
    }

    // =====================================
    // CREATE PAGING CURSOR
    // =====================================

    public string CreatePagingCursor(
        Guid userId,
        string filter,
        DateTime createdAt,
        Guid notificationId,
        DateTime utcNow)
    {
        NotificationValidator.ValidateId(
            userId, nameof(userId));

        NotificationValidator.ValidateId(
            notificationId,
            nameof(notificationId));

        ValidateFilter(filter);

        NotificationValidator.ValidateUtc(
            createdAt, nameof(createdAt));

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        if (createdAt > utcNow)
        {
            throw new ValidationException(
                "Invalid paging cursor timestamp.");
        }

        var payload = new CursorPayload
        {
            UserId = userId,
            Filter = filter,
            CreatedAt = createdAt,
            NotificationId = notificationId,
            IssuedAt = utcNow,
            ExpiresAt = utcNow.Add(CursorLifetime)
        };

        return _cursorProtector.Protect(
            JsonSerializer.Serialize(payload));
    }

    // =====================================
    // VALIDATE PAGING CURSOR
    // =====================================

    public (DateTime CreatedAt, Guid NotificationId)
        ValidatePagingCursor(
            Guid userId,
            string filter,
            string cursor,
            DateTime utcNow)
    {
        NotificationValidator.ValidateId(
            userId, nameof(userId));

        ValidateFilter(filter);

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        var payload =
            Unprotect<CursorPayload>(
                _cursorProtector,
                cursor);

        NotificationValidator.ValidateId(
            payload.UserId,
            "CursorUserId");

        if (payload.UserId != userId)
        {
            throw new ValidationException(
                "Invalid notification cursor.");
        }

        if (!string.Equals(
            payload.Filter,
            filter,
            StringComparison.Ordinal))
        {
            throw new ValidationException(
                "Invalid notification cursor filter.");
        }

        NotificationValidator.ValidateId(
            payload.NotificationId,
            "NotificationId");

        NotificationValidator.ValidateUtc(
            payload.CreatedAt,
            "CreatedAt");

        NotificationValidator.ValidateUtc(
            payload.IssuedAt,
            "IssuedAt");

        NotificationValidator.ValidateUtc(
            payload.ExpiresAt,
            "ExpiresAt");

        if (payload.CreatedAt > payload.IssuedAt ||
            payload.IssuedAt > utcNow ||
            payload.ExpiresAt <= payload.IssuedAt ||
            payload.ExpiresAt - payload.IssuedAt >
                CursorLifetime ||
            utcNow >= payload.ExpiresAt)
        {
            throw new ValidationException(
                "Invalid or expired notification cursor.");
        }

        return (
            payload.CreatedAt,
            payload.NotificationId);
    }

    // =====================================
    // COMMON TOKEN VALIDATION
    // =====================================

    private static T Unprotect<T>(
        IDataProtector protector,
        string token)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(token) ||
            token.Length > MaximumTokenLength)
        {
            throw new ValidationException(
                "Invalid notification token.");
        }

        NotificationValidator.ValidateOpaqueValue(
            token,
            "NotificationToken");

        try
        {
            string json =
                protector.Unprotect(token);

            return JsonSerializer.Deserialize<T>(json)
                ?? throw new ValidationException(
                    "Invalid notification token payload.");
        }
        catch (CryptographicException)
        {
            throw new ValidationException(
                "Invalid notification token.");
        }
        catch (JsonException)
        {
            throw new ValidationException(
                "Invalid notification token.");
        }
        catch (FormatException)
        {
            throw new ValidationException(
                "Invalid notification token.");
        }
    }

    private static void ValidateFilter(string filter)
    {
        if (filter != "all" &&
            filter != "unread")
        {
            throw new ValidationException(
                "Invalid notification filter.");
        }
    }

    public sealed class CursorPayload
    {
        public Guid UserId { get; init; }

        public string Filter { get; init; }
            = string.Empty;

        public Guid NotificationId { get; init; }

        public DateTime CreatedAt { get; init; }

        public DateTime IssuedAt { get; init; }

        public DateTime ExpiresAt { get; init; }
    }
}