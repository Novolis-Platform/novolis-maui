namespace Novolis.Maui.WebView;

internal static class SecureHtmlWebViewExternalNavigation
{
    internal static async Task OpenAsync(SecureHtmlWebView host, Uri uri)
    {
        if (host.TryRaiseExternalNavigation(uri))
            return;

        await Launcher.Default.OpenAsync(uri).ConfigureAwait(false);
    }
}