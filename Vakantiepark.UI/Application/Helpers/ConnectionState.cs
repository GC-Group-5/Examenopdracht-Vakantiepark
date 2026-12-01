using Microsoft.JSInterop;

namespace Vakantiepark.UI.Application.Helpers
{
    // US-21: whether the app can reach the server. Pages refresh their data when it comes back.
    public class ConnectionState
    {
        // The browser sends no event when a server that did not answer is back, so the app tries again after this.
        private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(30);

        private readonly IJSRuntime JSRuntime;
        private bool browserOnline = true;
        private bool serverReachable = true;
        private Timer? retryTimer;

        public ConnectionState(IJSRuntime jsRuntime)
        {
            JSRuntime = jsRuntime;
        }

        // Offline is also a phone that has a network but no answer from the server, such as weak park wifi.
        public bool IsOnline => browserOnline && serverReachable;

        public event Action? Changed;

        // Called once at start-up; the browser then reports every change (window.watchConnection in index.html).
        public async Task StartAsync()
            => browserOnline = await JSRuntime.InvokeAsync<bool>("watchConnection", DotNetObjectReference.Create(this));

        [JSInvokable]
        public void OnConnectionChanged(bool isOnline)
        {
            browserOnline = isOnline;
            if (isOnline)
                StopRetry();

            Changed?.Invoke();
        }

        // Called by HttpService when a request got no answer at all.
        public void ReportServerUnreachable()
        {
            if (!serverReachable)
                return;

            serverReachable = false;
            retryTimer = new Timer(_ => ReportServerReachable(), null, RetryAfter, Timeout.InfiniteTimeSpan);
            Changed?.Invoke();
        }

        // Called by HttpService on every answer, and by the retry: pages then load again, which shows whether it is back.
        public void ReportServerReachable()
        {
            if (serverReachable)
                return;

            StopRetry();
            Changed?.Invoke();
        }

        private void StopRetry()
        {
            serverReachable = true;
            retryTimer?.Dispose();
            retryTimer = null;
        }
    }
}
