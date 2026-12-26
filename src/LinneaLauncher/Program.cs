using FufuLauncher.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace LinneaLauncher;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 &&
            string.Equals(args[0], "--elevated-inject", StringComparison.OrdinalIgnoreCase))
        {
            Environment.Exit(Environment.ExitCode = ElevatedInjectionRunner.Run(args));
            return;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();

        // Single instance per data profile. Keys belong to this launcher only: data lives in
        // %LocalAppData%\LinneaLauncher (tests: <home>\LinneaLauncher.Preview), not shared with FufuLauncher.
        var isPreview = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FUFU_TEST_RECT"));
        var instanceKey = isPreview ? "LinneaLauncher.Preview" : "LinneaLauncher";
        try
        {
            var mainInstance = AppInstance.FindOrRegisterForKey(instanceKey);
            if (!mainInstance.IsCurrent)
            {
                var activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
                mainInstance.RedirectActivationToAsync(activationArgs).AsTask().Wait(3000);
                return;
            }
        }
        catch
        {
            // AppLifecycle is best-effort; never block startup because of it.
        }

        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
