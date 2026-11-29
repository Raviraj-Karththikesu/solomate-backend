using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.Notifications.Application;
using Solo_Mate_backend.Services.Notifications.Security;

namespace Solo_Mate_backend.Controllers.Notifications;

/// <summary>
/// Notifications REST API (Task 07 section 09). Identity and session come only from the
/// validated token (sub, sid); there is no public send endpoint.
/// </summary>
[NonController]
[ApiController]
[Route("api/v1/me")]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[NotificationProblem]
public sealed class NotificationsController(
    INotificationService notifications,
    INotificationPreferenceService preferences,
    IDeviceRegistrationService devices) : ControllerBase
{
    [HttpPut("devices/{installationId}")]
    public async Task<ActionResult<DeviceRegistrationResponse>> RegisterDevice(string installationId,
        [FromBody] DeviceRegistrationRequest body, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        return Ok(await devices.RegisterAsync(user, session, installationId, body, cancellationToken));
    }

    [HttpDelete("devices/{installationId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeactivateDevice(string installationId, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        await devices.DeactivateAsync(user, session, installationId, cancellationToken);
        return NoContent();
    }

    [HttpGet("notifications")]
    public async Task<ActionResult<NotificationPage>> GetNotifications([FromQuery] string? filter, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        return Ok(await notifications.GetNotificationsAsync(user, session, new NotificationQuery
        {
            Filter = filter ?? "all", Cursor = cursor, Limit = limit ?? 20
        }, cancellationToken));
    }

    [HttpPatch("notifications/{notificationId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(Guid notificationId, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        await notifications.MarkReadAsync(user, session, notificationId, cancellationToken);
        return NoContent();
    }

    [HttpPost("notifications/read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead([FromBody] ReadAllRequest body, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        await notifications.MarkAllReadAsync(user, session, body, cancellationToken);
        return NoContent();
    }

    [HttpGet("notifications/{notificationId:guid}/target")]
    public async Task<ActionResult<TargetResolutionDto>> ResolveTarget(Guid notificationId, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        return Ok(await notifications.ResolveTargetAsync(user, session, notificationId, cancellationToken));
    }

    [HttpGet("notification-preferences")]
    public async Task<ActionResult<NotificationPreferenceDto>> GetPreferences(CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        return Ok(await preferences.GetPreferencesAsync(user, session, cancellationToken));
    }

    [HttpPut("notification-preferences")]
    public async Task<ActionResult<NotificationPreferenceDto>> UpdatePreferences(
        [FromBody] UpdateNotificationPreferenceRequest body, CancellationToken cancellationToken)
    {
        var (user, session) = Identity();
        return Ok(await preferences.UpdatePreferencesAsync(user, session, body, cancellationToken));
    }

    private (Guid User, Guid Session) Identity()
    {
        static Guid Read(System.Security.Claims.ClaimsPrincipal principal, string type)
        {
            var claims = principal.FindAll(type).ToArray();
            return claims.Length == 1 && Guid.TryParseExact(claims[0].Value, "D", out var id) && id != Guid.Empty
                ? id : throw new UnauthorizedAccessException("Session identity required.");
        }
        return (Read(User, AuthConstants.JwtClaims.Subject), Read(User, AuthConstants.JwtClaims.SessionFamilyId));
    }
}

/// <summary>Maps the Notification module's existing exception types to RFC 7807 (Task 07 section 09 codes).</summary>
public sealed class NotificationProblemAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.ExceptionHandled) return;
        (int Status, string Code, string Title)? mapped = context.Exception switch
        {
            NotificationBoundaryExpiredException => (409, NotificationBoundaryExpiredException.ErrorCode, "Read-all boundary expired"),
            NotificationConflictException conflict => (409, conflict.Code, "Preference version conflict"),
            NotFoundException => (404, "NOT_FOUND", "Resource not found"),
            ValidationException => (400, "INVALID_REQUEST", "Invalid notification request"),
            UnauthorizedAccessException => (403, "ACCOUNT_NOT_ELIGIBLE", "Access denied"),
            _ => null
        };
        if (mapped is not { } m) return;

        var problem = new ProblemDetails { Status = m.Status, Title = m.Title, Instance = context.HttpContext.Request.Path };
        problem.Extensions["code"] = m.Code;
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        var result = new ObjectResult(problem) { StatusCode = m.Status };
        result.ContentTypes.Add("application/problem+json");
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        context.Result = result;
        context.ExceptionHandled = true;
    }
}

public sealed class NotificationsControllerFeatureProvider(bool enabled) : IApplicationFeatureProvider<ControllerFeature>
{
    private static readonly TypeInfo Controller = typeof(NotificationsController).GetTypeInfo();

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        feature.Controllers.Remove(Controller);
        if (enabled) feature.Controllers.Add(Controller);
    }
}
