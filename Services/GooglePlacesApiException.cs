using System.Net;

namespace UltimateManager.Services;

/// <summary>Indicates that a Google Places or Geocoding request was rejected or failed.</summary>
public sealed class GooglePlacesApiException : HttpRequestException
{
    public GooglePlacesApiException(string operation, HttpStatusCode statusCode, string? serviceStatus = null)
        : base($"{operation} failed with HTTP {(int)statusCode} ({statusCode})" +
               (string.IsNullOrWhiteSpace(serviceStatus) ? string.Empty : $" and service status '{serviceStatus}'."),
            null,
            statusCode)
    {
        Operation = operation;
        ServiceStatus = serviceStatus;
    }

    public string Operation { get; }
    public string? ServiceStatus { get; }
}
