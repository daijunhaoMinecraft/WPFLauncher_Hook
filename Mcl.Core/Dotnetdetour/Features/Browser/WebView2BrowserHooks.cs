using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using CefSharp;
using CefSharp.Wpf;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     CefSharp/host hooks for the opt-in WebView2 backend. The DesignMode switch makes CefSharp.Wpf's
///     own constructor skip NoInliningConstructor (and CEF initialization) while keeping a fully valid
///     WPF control; the remaining hooks redirect browser methods used by the host to the WebView2 adapter.
///     Only installed when <see cref="WebView2Runtime.IsActive"/> is true, so the default CEF path is
///     untouched.
/// </summary>
public class WebView2BrowserHooks : IMethodHook, IConditionalHook
{
    public bool IsEnabled => WebView2Runtime.IsActive;

    [OriginalMethod]
    public static bool GetIsInDesignMode_Original(DependencyObject element)
    {
        return false;
    }

    [HookMethod("System.ComponentModel.DesignerProperties", "GetIsInDesignMode", nameof(GetIsInDesignMode_Original))]
    public static bool GetIsInDesignModeHook(DependencyObject element)
    {
        if (element is ChromiumWebBrowser) return true;
        return GetIsInDesignMode_Original(element);
    }

    [HookMethod(typeof(ChromiumWebBrowser), "get_JavascriptObjectRepository")]
    public static IJavascriptObjectRepository GetJavascriptObjectRepositoryHook(ChromiumWebBrowser instance)
    {
        return WebView2BrowserRegistry.GetOrCreateRepository(instance);
    }

    [HookMethod(typeof(ChromiumWebBrowser), "OnIsBrowserInitializedChanged")]
    public static void OnIsBrowserInitializedChangedHook(ChromiumWebBrowser instance, bool oldValue, bool newValue)
    {
        // CEF's implementation calls GetZoomLevelAsync (native) when the property becomes true. The
        // WebView2 adapter owns the browser-initialized notification and raises the event itself.
    }

    [OriginalMethod]
    public static void Dispose_Original(ChromiumWebBrowser instance, bool disposing)
    {
    }

    [HookMethod(typeof(ChromiumWebBrowser), "Dispose", nameof(Dispose_Original))]
    public static void DisposeHook(ChromiumWebBrowser instance, bool disposing)
    {
        if (disposing) WebView2BrowserRegistry.DisposeHost(instance);
        try
        {
            Dispose_Original(instance, disposing);
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "ChromiumWebBrowser.Dispose 清理异常: " + ex.Message);
        }
    }

    [HookMethod("WPFLauncher.View.ChromeBrowser", "c")]
    public static bool CefInitializeHook()
    {
        // Startup gate: leave CEF uninitialized. The host treats true as "browser subsystem ready".
        return true;
    }

    [HookMethod("WPFLauncher.View.ChromeBrowser", "d")]
    public static void CefShutdownHook()
    {
        // CEF is never initialized in this mode.
    }

    [OriginalMethod]
    public static void ChromeBrowserLoad_Original(ChromiumWebBrowser instance, string url)
    {
    }

    [HookMethod("WPFLauncher.View.ChromeBrowser", "e", nameof(ChromeBrowserLoad_Original))]
    public static void ChromeBrowserLoadHook(ChromiumWebBrowser instance, string url)
    {
        try
        {
            if (WebView2BrowserRegistry.TryGet(instance, out var host)) host.NavigateFromHost(url);
        }
        catch (Exception ex)
        {
            PluginLog.Error("WebView2", ex, "WebView2 导航请求失败");
        }

        // Preserve the host's own method (it raises the custom URL-changed event used by hb/WebProgress).
        ChromeBrowserLoad_Original(instance, url);
    }

    [HookMethod("WPFLauncher.View.ChromeBrowser", "f")]
    public static void ChromeBrowserBackHook(ChromiumWebBrowser instance)
    {
        try
        {
            if (WebView2BrowserRegistry.TryGet(instance, out var host)) host.GoBack();
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "WebView2 后退失败: " + ex.Message);
        }
    }

    [HookMethod("WPFLauncher.View.ChromeBrowser", "g")]
    public static void ChromeBrowserForwardHook(ChromiumWebBrowser instance)
    {
        try
        {
            if (WebView2BrowserRegistry.TryGet(instance, out var host)) host.GoForward();
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "WebView2 前进失败: " + ex.Message);
        }
    }
}

/// <summary>Script/reload extension method redirects. Only the overloads used by the host are hooked.</summary>
public class WebView2ExtensionHooks : IMethodHook, IConditionalHook
{
    public bool IsEnabled => WebView2Runtime.IsActive;

    [OriginalMethod]
    public static void Reload_Original(IChromiumWebBrowserBase browser)
    {
    }

    [HookMethod(typeof(WebBrowserExtensions), "Reload", nameof(Reload_Original))]
    public static void ReloadHook(IChromiumWebBrowserBase browser)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host)) host.Reload();
        else Reload_Original(browser);
    }

    [OriginalMethod]
    public static void ReloadCache_Original(IChromiumWebBrowserBase browser, bool ignoreCache)
    {
    }

    [HookMethod(typeof(WebBrowserExtensions), "Reload", nameof(ReloadCache_Original))]
    public static void ReloadCacheHook(IChromiumWebBrowserBase browser, bool ignoreCache)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host)) host.Reload();
        else ReloadCache_Original(browser, ignoreCache);
    }

    [OriginalMethod]
    public static void ExecuteScript_Original(IChromiumWebBrowserBase browser, string script)
    {
    }

    [HookMethod(typeof(WebBrowserExtensions), "ExecuteScriptAsync", nameof(ExecuteScript_Original))]
    public static void ExecuteScriptHook(IChromiumWebBrowserBase browser, string script)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host)) host.ExecuteScript(script);
        else ExecuteScript_Original(browser, script);
    }

    [OriginalMethod]
    public static void ExecuteScriptMethod_Original(IChromiumWebBrowserBase browser, string methodName, object[] args)
    {
    }

    [HookMethod(typeof(WebBrowserExtensions), "ExecuteScriptAsync", nameof(ExecuteScriptMethod_Original))]
    public static void ExecuteScriptMethodHook(IChromiumWebBrowserBase browser, string methodName, object[] args)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host))
        {
            var script = WebBrowserExtensions.GetScriptForJavascriptMethodWithArgs(methodName, args ?? Array.Empty<object>());
            host.ExecuteScript(script);
        }
        else
        {
            ExecuteScriptMethod_Original(browser, methodName, args);
        }
    }

    [OriginalMethod]
    public static Task<JavascriptResponse> EvaluateScript_Original(IChromiumWebBrowserBase browser, string script,
        TimeSpan? timeout, bool useImmediatelyInvokedFuncExpression)
    {
        return null;
    }

    [HookMethod(typeof(WebBrowserExtensions), "EvaluateScriptAsync", nameof(EvaluateScript_Original))]
    public static Task<JavascriptResponse> EvaluateScriptHook(IChromiumWebBrowserBase browser, string script,
        TimeSpan? timeout, bool useImmediatelyInvokedFuncExpression)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host)) return host.EvaluateScript(script);
        return EvaluateScript_Original(browser, script, timeout, useImmediatelyInvokedFuncExpression);
    }

    [OriginalMethod]
    public static Task<JavascriptResponse> EvaluateScriptMethod_Original(IChromiumWebBrowserBase browser,
        string methodName, object[] args)
    {
        return null;
    }

    [HookMethod(typeof(WebBrowserExtensions), "EvaluateScriptAsync", nameof(EvaluateScriptMethod_Original))]
    public static Task<JavascriptResponse> EvaluateScriptMethodHook(IChromiumWebBrowserBase browser,
        string methodName, object[] args)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host))
        {
            var script = WebBrowserExtensions.GetScriptForJavascriptMethodWithArgs(methodName, args ?? Array.Empty<object>());
            return host.EvaluateScript(script);
        }

        return EvaluateScriptMethod_Original(browser, methodName, args);
    }

    [OriginalMethod]
    public static Task<JavascriptResponse> EvaluateScriptTimeoutMethod_Original(IChromiumWebBrowserBase browser,
        TimeSpan? timeout, string methodName, object[] args)
    {
        return null;
    }

    [HookMethod(typeof(WebBrowserExtensions), "EvaluateScriptAsync", nameof(EvaluateScriptTimeoutMethod_Original))]
    public static Task<JavascriptResponse> EvaluateScriptTimeoutMethodHook(IChromiumWebBrowserBase browser,
        TimeSpan? timeout, string methodName, object[] args)
    {
        if (WebView2BrowserRegistry.TryGet(browser, out var host))
        {
            var script = WebBrowserExtensions.GetScriptForJavascriptMethodWithArgs(methodName, args ?? Array.Empty<object>());
            return host.EvaluateScript(script);
        }

        return EvaluateScriptTimeoutMethod_Original(browser, timeout, methodName, args);
    }
}
