using Microsoft.JSInterop;

namespace Vakantiepark.UI.Application.Helpers
{
    // US-21: whether the phone has a connection. Pages refresh their data when it comes back.
    public class ConnectionState
    {
        private readonly IJSRuntime JSRuntime;

        public ConnectionState(IJSRuntime jsRuntime)
        {
            JSRuntime = jsRuntime;
        }

        public bool IsOnline { get; private set; } = true;

        public event Action? Changed;

        // Called once at start-up; the browser then reports every change (window.watchConnection in index.html).
        public async Task StartAsync()
            => IsOnline = await JSRuntime.InvokeAsync<bool>("watchConnection", DotNetObjectReference.Create(this));

        [JSInvokable]
        public void OnConnectionChanged(bool isOnline)
        {
            IsOnline = isOnline;
            Changed?.Invoke();
        }
    }
}
