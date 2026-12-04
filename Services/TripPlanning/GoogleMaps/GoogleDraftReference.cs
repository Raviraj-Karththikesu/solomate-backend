using System.Security.Cryptography;
using System.Text;

namespace Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

// Deterministic internal identity for a district-scoped Google place reference.
internal static class GoogleDraftReference
{
    internal static Guid Create(Guid districtId, string placeId) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"SoloMate.GoogleDraft.v1:{districtId:D}:{placeId}"))[..16]);

    internal static bool IsValidPlaceId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 512 &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
