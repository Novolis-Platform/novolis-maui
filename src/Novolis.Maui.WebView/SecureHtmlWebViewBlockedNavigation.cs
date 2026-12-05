namespace Novolis.Maui.WebView;

internal static class SecureHtmlWebViewBlockedNavigation
{
    internal static async Task ApplyAsync(
        SecureHtmlWebView host,
        WebNavigatingEventArgs args,
        WebViewNavigationDecision decision)
    {
        args.Cancel = true;
        if (decision is WebViewNavigationDecision.HandleInternally)
        {
            if (Uri.TryCreate(args.Url, UriKind.Absolute, out var hostUri))
                host.RaiseHostNavigation(hostUri);
            return;
        }

        if (decision is not WebViewNavigationDecision.OpenExternally)
            return;

        if (!Uri.TryCreate(args.Url, UriKind.Absolute, out var uri))
            return;

        await SecureHtmlWebViewExternalNavigation.OpenAsync(host, uri);
    }
}