namespace Novolis.Maui.WebView;

internal static class SecureHtmlWebViewNavigationHandler
{
    internal static async Task HandleAsync(
        SecureHtmlWebView host,
        WebNavigatingEventArgs args,
        string? documentFileUri)
    {
        if (HtmlTempDocument.IsSameDocument(args.Url, documentFileUri))
            return;

        var decision = WebViewNavigationPolicy.Decide(args.Url);
        if (decision is WebViewNavigationDecision.Allow)
            return;

        await SecureHtmlWebViewBlockedNavigation.ApplyAsync(host, args, decision);
    }
}