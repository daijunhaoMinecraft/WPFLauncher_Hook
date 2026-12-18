using System.Runtime.CompilerServices;
using CefSharp;
using CefSharp.Internals;
using CefSharp.Wpf;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>Per-browser association between a host ChromiumWebBrowser and its WebView2 adapter/repository.</summary>
internal static class WebView2BrowserRegistry
{
    private static readonly ConditionalWeakTable<ChromiumWebBrowser, JavascriptObjectRepository> Repositories =
        new ConditionalWeakTable<ChromiumWebBrowser, JavascriptObjectRepository>();

    private static readonly ConditionalWeakTable<ChromiumWebBrowser, WebView2BrowserHost> Hosts =
        new ConditionalWeakTable<ChromiumWebBrowser, WebView2BrowserHost>();

    /// <summary>
    ///     CefSharp's real repository gives the host the expected Settings/Register API. It must be
    ///     per browser instance because registering "cefsharpBridge" on a shared repository throws.
    /// </summary>
    public static IJavascriptObjectRepository GetOrCreateRepository(ChromiumWebBrowser browser)
    {
        var repository = Repositories.GetValue(browser, _ => new JavascriptObjectRepository());
        GetOrCreateHost(browser);
        return repository;
    }

    public static WebView2BrowserHost GetOrCreateHost(ChromiumWebBrowser browser)
    {
        return Hosts.GetValue(browser, instance => new WebView2BrowserHost(instance));
    }

    public static bool TryGet(ChromiumWebBrowser browser, out WebView2BrowserHost host)
    {
        if (browser != null && Hosts.TryGetValue(browser, out host)) return true;
        host = null;
        return false;
    }

    public static bool TryGet(IChromiumWebBrowserBase browser, out WebView2BrowserHost host)
    {
        if (browser is ChromiumWebBrowser chromium &&
            Hosts.TryGetValue(chromium, out host))
        {
            return true;
        }

        host = null;
        return false;
    }

    public static void DisposeHost(ChromiumWebBrowser browser)
    {
        if (browser == null) return;
        if (Hosts.TryGetValue(browser, out var host)) host.Dispose();
    }
}
