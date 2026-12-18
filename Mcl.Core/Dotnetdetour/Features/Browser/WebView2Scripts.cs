namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     JavaScript injected at document start. The host's H5 pages expect window.cefsharpBridge to
///     exist before their scripts run and call onAppInit("") / receiveMessage(base64). Messages go
///     through WebView2's WebMessage channel and are dispatched to the real host CefsharpBridge object.
/// </summary>
internal static class WebView2Scripts
{
    public const string MessagePrefix = "__mcl_webview2__";

    public const string DocumentStartScript = @"
(function () {
    if (window.__mclWebView2BridgeInstalled) { return; }
    window.__mclWebView2BridgeInstalled = true;
    function post(method, args) {
        try {
            if (window.chrome && window.chrome.webview) {
                window.chrome.webview.postMessage('__mcl_webview2__' + JSON.stringify({ m: method, a: args || [] }));
            }
        } catch (e) { }
    }
    var bridge = {
        onAppInit: function (data) { post('onAppInit', [data == null ? '' : String(data)]); },
        receiveMessage: function (content) { post('receiveMessage', [content == null ? '' : String(content)]); }
    };
    bridge.OnAppInit = bridge.onAppInit;
    bridge.ReceiveMessage = bridge.receiveMessage;
    try {
        Object.defineProperty(window, 'cefsharpBridge', {
            value: bridge, configurable: true, enumerable: true, writable: false
        });
    } catch (e) {
        window.cefsharpBridge = bridge;
    }
    window.addEventListener('keydown', function (e) {
        try {
            var isDevToolsKey = e.key === 'F12' ||
                (e.ctrlKey && e.shiftKey && (e.key === 'I' || e.key === 'i'));
            if (isDevToolsKey) {
                post('devtools', []);
            }
        } catch (e2) { }
    }, true);
})();
";
}
