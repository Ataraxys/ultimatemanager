using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Converts the editor's core contact inputs into the persisted legacy Client model.
/// This mapping is kept independent of ViewModel state and uses the shared input rules.
/// </summary>
internal static class ClientEditClientMapper
{
    internal static Client Map(
        Guid clientId,
        DateTime createdAt,
        string? identity,
        string? tagsText,
        string? phoneNumber,
        string? email,
        string? address,
        string? postalCode,
        string? city,
        string? country,
        double? latitude,
        double? longitude,
        string? comment,
        DateTime updatedAt)
    {
        var normalizedIdentity = identity?.Trim() ?? string.Empty;
        return new Client
        {
            Id = clientId,
            Identity = normalizedIdentity,
            FirstName = normalizedIdentity,
            LastName = string.Empty,
            TagsJson = JsonSerializer.Serialize(ClientTagInputOperations.ParseTags(tagsText)),
            PhoneNumber = phoneNumber?.Trim() ?? string.Empty,
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            Address = address?.Trim() ?? string.Empty,
            PostalCode = postalCode?.Trim() ?? string.Empty,
            City = city?.Trim() ?? string.Empty,
            Country = country?.Trim() ?? string.Empty,
            Latitude = latitude,
            Longitude = longitude,
            Comment = comment?.Trim() ?? string.Empty,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };
    }
}
