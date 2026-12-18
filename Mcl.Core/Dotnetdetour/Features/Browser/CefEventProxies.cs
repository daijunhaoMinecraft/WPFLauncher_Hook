using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using CefSharp;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Minimal IBrowser/IFrame stand-ins passed to the host's CefSharp event handlers. Host handlers
///     only read Browser.MainFrame.Url, Frame.Url/IsValid and LoadErrorEventArgs.FailedUrl.
/// </summary>
internal sealed class CefProxy : RealProxy
{
    private readonly Dictionary<string, object> _properties;

    private CefProxy(Type interfaceType, Dictionary<string, object> properties) : base(interfaceType)
    {
        _properties = properties;
    }

    public static T Create<T>(Dictionary<string, object> properties) where T : class
    {
        var proxy = new CefProxy(typeof(T), properties);
        return (T)proxy.GetTransparentProxy();
    }

    public override IMessage Invoke(IMessage message)
    {
        var call = message as IMethodCallMessage;
        if (call == null) return null;

        var name = call.MethodName;
        if (name.StartsWith("get_", StringComparison.Ordinal))
        {
            if (_properties.TryGetValue(name.Substring(4), out var value))
                return new ReturnMessage(value, null, 0, null, call);
        }
        else if (name.StartsWith("set_", StringComparison.Ordinal))
        {
            if (call.InArgs != null && call.InArgs.Length > 0)
                _properties[name.Substring(4)] = call.InArgs[0];
            return new ReturnMessage(null, null, 0, null, call);
        }
        else if (name == "GetMainFrame" || name == "GetFocusedFrame")
        {
            _properties.TryGetValue("MainFrame", out var frame);
            return new ReturnMessage(frame, null, 0, null, call);
        }

        var returnType = call.MethodBase is MethodInfo info ? info.ReturnType : typeof(void);
        var defaultValue = returnType == typeof(void) || !returnType.IsValueType
            ? null
            : Activator.CreateInstance(returnType);
        return new ReturnMessage(defaultValue, null, 0, null, call);
    }
}

/// <summary>Mutable fake CEF browser/frame pair reused for the events of one WebView2 adapter.</summary>
internal sealed class CefEventArguments
{
    private readonly Dictionary<string, object> _browserProperties;
    private readonly Dictionary<string, object> _frameProperties;

    public CefEventArguments()
    {
        _frameProperties = new Dictionary<string, object>
        {
            ["Url"] = string.Empty,
            ["IsValid"] = true,
            ["IsMain"] = true,
            ["Name"] = "main"
        };
        Frame = CefProxy.Create<IFrame>(_frameProperties);

        _browserProperties = new Dictionary<string, object>
        {
            ["MainFrame"] = Frame,
            ["FocusedFrame"] = Frame,
            ["IsDisposed"] = false,
            ["Identifier"] = 1,
            ["CanGoBack"] = false,
            ["CanGoForward"] = false,
            ["IsLoading"] = false
        };
        Browser = CefProxy.Create<IBrowser>(_browserProperties);
    }

    public IFrame Frame { get; }
    public IBrowser Browser { get; }

    public void SetUrl(string url)
    {
        url = url ?? string.Empty;
        _frameProperties["Url"] = url;
        _frameProperties["IsValid"] = true;
        _browserProperties["MainFrame"] = Frame;
    }

    public void SetHistory(bool canGoBack, bool canGoForward, bool isLoading)
    {
        _browserProperties["CanGoBack"] = canGoBack;
        _browserProperties["CanGoForward"] = canGoForward;
        _browserProperties["IsLoading"] = isLoading;
    }
}
