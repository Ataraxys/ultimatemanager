namespace Microsoft.Maui.Devices.Sensors
{
    public sealed class Location(double latitude, double longitude)
    {
        public double Latitude { get; } = latitude;
        public double Longitude { get; } = longitude;
    }
}

namespace Microsoft.Maui.ApplicationModel
{
    public static class MainThread
    {
        public static Task InvokeOnMainThreadAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    public static class Launcher
    {
        public static LauncherDefault Default { get; } = new();
    }

    public sealed class LauncherDefault
    {
        public Task<bool> OpenAsync(string uri) => Task.FromResult(true);
    }

    public static class Clipboard
    {
        public static ClipboardDefault Default { get; } = new();
    }

    public sealed class ClipboardDefault
    {
        public Task SetTextAsync(string text) => Task.CompletedTask;
    }
}


namespace Microsoft.Maui.Controls
{
    public sealed class Keyboard
    {
        public static Keyboard Default { get; } = new();
        public static Keyboard Numeric { get; } = new();
        public static Keyboard Email { get; } = new();
        public static Keyboard Url { get; } = new();
    }
}
