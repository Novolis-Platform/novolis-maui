namespace Novolis.Maui.Agent;

internal static class CrashGuardAppName
{
    private static string _value = "Novolis.Maui";

    internal static string Value => _value;

    internal static void Initialize(string appName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appName);
        _value = appName.Trim();
    }
}