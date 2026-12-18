using System;
using System.Diagnostics;
using System.Reflection;
using CefSharp.Wpf;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Reflection bridges into the host's obfuscated-but-public CefsharpBridge and ChromeBrowser popup
///     policy. Keeping these lookups in one place makes the host coupling easy to audit when the
///     launcher version changes.
/// </summary>
internal static class WebView2HostContract
{
    private static readonly object Gate = new object();
    private static PropertyInfo _bridgeProperty;
    private static PropertyInfo _blockNewWindowProperty;
    private static MethodInfo _onAppInitMethod;
    private static MethodInfo _receiveMessageMethod;
    private static Type _popupArgsType;
    private static MethodInfo _popupPolicyMethod;
    private static bool _resolved;

    private static void Resolve(ChromiumWebBrowser browser)
    {
        if (_resolved || browser == null) return;
        lock (Gate)
        {
            if (_resolved) return;
            var type = browser.GetType();
            _bridgeProperty = type.GetProperty("bridge", BindingFlags.Instance | BindingFlags.Public);
            _blockNewWindowProperty = type.GetProperty("BlockNewWindow", BindingFlags.Instance | BindingFlags.Public);
            _popupArgsType = type.Assembly.GetType("WPFLauncher.View.cs", false);
            if (_popupArgsType != null)
            {
                _popupPolicyMethod = type.GetMethod("i", BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { _popupArgsType }, null);
            }

            _resolved = true;
        }
    }

    public static bool TryInvokeBridge(ChromiumWebBrowser browser, string methodName, params object[] args)
    {
        try
        {
            Resolve(browser);
            var bridge = _bridgeProperty?.GetValue(browser);
            if (bridge == null) return false;

            MethodInfo method;
            lock (Gate)
            {
                if (methodName == "OnAppInit")
                {
                    if (_onAppInitMethod == null)
                        _onAppInitMethod = bridge.GetType().GetMethod("OnAppInit",
                            BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                    method = _onAppInitMethod;
                }
                else if (methodName == "ReceiveMessage")
                {
                    if (_receiveMessageMethod == null)
                        _receiveMessageMethod = bridge.GetType().GetMethod("ReceiveMessage",
                            BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                    method = _receiveMessageMethod;
                }
                else
                {
                    method = null;
                }
            }

            if (method == null) return false;
            method.Invoke(bridge, args);
            return true;
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            PluginLog.Error("WebView2", "调用宿主桥接方法失败 " + methodName + ": " + inner.Message);
            return false;
        }
    }

    /// <summary>
    ///     Reuses the host's own popup classifier (ChromeBrowser.i(cs)): MCRoom links open/reuse the
    ///     live-room window, BlockNewWindow navigates the current browser, everything else opens the
    ///     system default browser. Returns true when the caller should navigate the current browser.
    /// </summary>
    public static bool InvokePopupPolicy(ChromiumWebBrowser browser, string url)
    {
        try
        {
            Resolve(browser);
            if (_popupPolicyMethod != null && _popupArgsType != null)
            {
                var popupArgs = Activator.CreateInstance(_popupArgsType);
                SetProperty(popupArgs, "TargetUrl", url);
                SetProperty(popupArgs, "WebBrowser", browser);
                SetProperty(popupArgs, "Browser", browser);
                SetProperty(popupArgs, "LifeSpanHandler", browser.LifeSpanHandler);

                _popupPolicyMethod.Invoke(browser, new[] { popupArgs });
                return false;
            }
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            PluginLog.Debug("WebView2", "宿主弹窗路由失败，使用回退策略: " + inner.Message);
        }

        var block = false;
        try
        {
            block = _blockNewWindowProperty?.GetValue(browser) is bool value && value;
        }
        catch
        {
            // Keep the conservative default below.
        }

        if (block) return true;

        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "外部浏览器打开失败: " + ex.Message);
        }

        return false;
    }

    private static void SetProperty(object target, string name, object value)
    {
        var property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
        if (property != null && property.CanWrite) property.SetValue(target, value, null);
    }
}
