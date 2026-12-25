/*
Headless host bridge for the ported FufuLauncher service layer.
The WinUI shell (LinneaLauncher) assigns Properties before resolving services.
*/

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace FufuLauncher;

public static class App
{
    public static IServiceProvider? Services
    {
        get;
        set;
    }

    public static Window? MainWindow
    {
        get;
        set;
    }

    public static T GetService<T>() where T : notnull
    {
        var services = Services ?? throw new InvalidOperationException("Core service provider is not initialized.");
        return services.GetRequiredService<T>();
    }
}
