using CefSharp;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;

namespace Mcl.Core.Dotnetdetour.Features.GeneralHooks;

public class EnableBrowseRightClick : IMethodHook, IConditionalHook
{
    // WebView2 provides its own native context menu; keep the CEF menu hook for the default backend.
    public bool IsEnabled => !Mcl.Core.Dotnetdetour.Features.Browser.WebView2Runtime.IsActive;

    [HookMethod("WPFLauncher.View.cz", "OnContextMenuCommand")]
    public bool OnContextMenuCommand(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame,
        IContextMenuParams parameters, CefMenuCommand commandId, CefEventFlags eventFlags)
    {
        return false;
    }
}