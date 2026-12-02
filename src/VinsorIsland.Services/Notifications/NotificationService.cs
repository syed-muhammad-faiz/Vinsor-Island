using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace VinsorIsland.Services.Notifications;

/// <summary>
/// Windows notification mirroring through UserNotificationListener.
/// Unpackaged desktop apps may be denied listener access by Windows; the service
/// degrades gracefully and reports availability instead of failing.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private static readonly string[] GenericBindings =
    {
        KnownNotificationBindings.ToastGeneric
    };

    private UserNotificationListener? _listener;
    private readonly HashSet<uint> _seen = new();
    private System.Threading.Timer? _timer;
    private bool _busy;
    private bool _primed;
    private bool _disposed;

    public bool IsSupported { get; private set; }
    public bool IsListening => _timer != null;
    public bool PreviewsEnabled { get; set; } = true;

    public event EventHandler<NotificationInfo>? NotificationArrived;
    public event EventHandler? AvailabilityChanged;

    public async Task InitializeAsync()
    {
        if (_disposed) return;
        try
        {
            var listener = UserNotificationListener.Current;
            var access = await listener.RequestAccessAsync().AsTask().ConfigureAwait(false);
            if (access == UserNotificationListenerAccessStatus.Allowed)
            {
                _listener = listener;
                IsSupported = true;
                AppLog.Info("Notification listener access granted.");
                await PollAsync(primeOnly: true).ConfigureAwait(false);
            }
            else
            {
                IsSupported = false;
                AppLog.Warn($"Notification listener access: {access}.");
            }
        }
        catch (Exception ex)
        {
            IsSupported = false;
            AppLog.Warn($"Notification listener unavailable: {ex.Message}");
        }

        AvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Start()
    {
        if (_disposed || !IsSupported || _timer != null) return;
        _timer = new System.Threading.Timer(_ => _ = PollAsync(false), null, 2500, 3000);
        AppLog.Info("Notification listener started.");
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private async Task PollAsync(bool primeOnly)
    {
        if (_listener == null || _disposed || _busy) return;
        _busy = true;
        try
        {
            var notifications = await _listener.GetNotificationsAsync(NotificationKinds.Toast).AsTask().ConfigureAwait(false);
            var fresh = new List<UserNotification>();

            foreach (var notification in notifications)
            {
                if (_seen.Add(notification.Id))
                {
                    fresh.Add(notification);
                }
            }

            if (!_primed || primeOnly)
            {
                _primed = true;
                return;
            }

            foreach (var notification in fresh.OrderBy(n => n.CreationTime).TakeLast(2))
            {
                var info = Extract(notification);
                if (info != null) NotificationArrived?.Invoke(this, info);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Notification poll failed: {ex.Message}");
        }
        finally
        {
            _busy = false;
        }
    }

    private NotificationInfo? Extract(UserNotification notification)
    {
        try
        {
            var appName = notification.AppInfo?.DisplayInfo?.DisplayName ?? "Notification";
            var binding = notification.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
            var texts = binding?.GetTextElements();
            if (texts == null || texts.Count == 0) return null;

            var title = texts[0]?.Text ?? "";
            var body = string.Join("  ·  ", texts.Skip(1).Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)));
            if (!PreviewsEnabled)
            {
                body = "Preview hidden by privacy settings";
            }

            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body)) return null;

            return new NotificationInfo
            {
                AppName = appName,
                Title = title,
                Body = body,
                Timestamp = notification.CreationTime.LocalDateTime,
                Glyph = "\uE7E7"
            };
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Stop();
        _listener = null;
    }
}
