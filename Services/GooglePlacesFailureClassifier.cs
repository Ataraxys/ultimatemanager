using System.Net;

namespace UltimateManager.Services;

public enum GooglePlacesFailureKind
{
    Configuration,
    AccessDenied,
    QuotaExceeded,
    NetworkUnavailable,
    ServiceUnavailable,
    Unknown
}

public static class GooglePlacesFailureClassifier
{
    public static GooglePlacesFailureKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is InvalidOperationException)
        {
            return GooglePlacesFailureKind.Configuration;
        }

        if (exception is GooglePlacesApiException googleException)
        {
            if (googleException.ServiceStatus is "REQUEST_DENIED" or "PERMISSION_DENIED" or "UNAUTHENTICATED")
            {
                return GooglePlacesFailureKind.AccessDenied;
            }

            if (googleException.ServiceStatus is "OVER_QUERY_LIMIT" or "OVER_DAILY_LIMIT" or "RESOURCE_EXHAUSTED")
            {
                return GooglePlacesFailureKind.QuotaExceeded;
            }

            if (googleException.ServiceStatus == "INVALID_ARGUMENT")
            {
                return GooglePlacesFailureKind.Configuration;
            }

            if (googleException.ServiceStatus is "UNAVAILABLE" or "INTERNAL" or "DEADLINE_EXCEEDED")
            {
                return GooglePlacesFailureKind.ServiceUnavailable;
            }

            if (googleException.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                return GooglePlacesFailureKind.AccessDenied;
            }

            if (googleException.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return GooglePlacesFailureKind.QuotaExceeded;
            }
        }

        // HttpClient reports its configured request timeout as TaskCanceledException.
        // Caller-driven cancellation is filtered by the UI before it reaches this classifier.
        if (exception is TaskCanceledException)
        {
            return GooglePlacesFailureKind.NetworkUnavailable;
        }

        if (exception is HttpRequestException httpException)
        {
            if (httpException.StatusCode is null)
            {
                return GooglePlacesFailureKind.NetworkUnavailable;
            }

            if (httpException.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                return GooglePlacesFailureKind.AccessDenied;
            }

            if (httpException.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return GooglePlacesFailureKind.QuotaExceeded;
            }

            if ((int)httpException.StatusCode.Value >= 500)
            {
                return GooglePlacesFailureKind.ServiceUnavailable;
            }
        }

        return GooglePlacesFailureKind.Unknown;
    }
}
