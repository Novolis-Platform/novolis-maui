namespace Novolis.Maui.Agent;

internal static class CrashGuardHandlerRegistry
{
    internal static void Register()
    {
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    static void OnUnhandledException(object? sender, UnhandledExceptionEventArgs args)
    {
        if (args.ExceptionObject is Exception exception)
            CrashGuard.ReportSilent(exception, "AppDomain.UnhandledException");
    }

    static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        CrashGuard.ReportSilent(args.Exception, "TaskScheduler.UnobservedTaskException");
        args.SetObserved();
    }
}