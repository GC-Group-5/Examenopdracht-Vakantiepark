using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.Web;
using System.Globalization;
using Vakantiepark.UI.Application.Helpers;

namespace Vakantiepark.UI
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<App>("#app");
            builder.RootComponents.Add<HeadOutlet>("head::after");

            CultureInfo culture = new CultureInfo("nl-NL");
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;

            builder.Services.RegisterDependencies(builder.Configuration);
            WebAssemblyHost host = builder.Build();

            await host.Services.GetRequiredService<ConnectionState>().StartAsync();
            await host.RunAsync();
        }
    }
}
