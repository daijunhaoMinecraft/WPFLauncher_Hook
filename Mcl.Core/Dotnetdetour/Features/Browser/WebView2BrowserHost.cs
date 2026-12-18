using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CefSharp;
using CefSharp.Wpf;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using Newtonsoft.Json.Linq;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Owns one WebView2 control displayed in place of a host ChromeBrowser. The cached CEF control
///     stays in the visual tree (collapsed) so host code that looks at Parent/bindings keeps working;
///     the WebView2 HWND is added as a sibling with the same Grid layout.
/// </summary>
internal sealed class WebView2BrowserHost : IDisposable
{
    private readonly ChromiumWebBrowser _browser;
    private readonly Dispatcher _dispatcher;
    private readonly CefEventArguments _events = new CefEventArguments();
    private readonly TaskCompletionSource<bool> _ready =
        new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<IDisposable> _webViewSubscriptions = new List<IDisposable>();
    private readonly List<IDisposable> _coreSubscriptions = new List<IDisposable>();

    private FrameworkElement _webView;
    private object _core;
    private object _environment;
    private Panel _hostPanel;
    private FrameworkElement _errorView;
    private Window _ownerWindow;
    private string _pendingUrl;
    private string _navigatingUrl = string.Empty;
    private bool _loaded;
    private bool _disposed;
    private bool _disposeScheduled;
    private DateTime _lastDevToolsRequestUtc = DateTime.MinValue;

    public WebView2BrowserHost(ChromiumWebBrowser browser)
    {
        _browser = browser ?? throw new ArgumentNullException(nameof(browser));
        _dispatcher = browser.Dispatcher;
        _browser.Loaded += OnBrowserLoaded;
        _browser.Unloaded += OnBrowserUnloaded;
    }

    public bool IsDisposed => _disposed;

    public void NavigateFromHost(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        RunOnUi(() =>
        {
            if (_disposed) return;
            _pendingUrl = url;
            if (_core != null) NavigateNow(url);
        });
    }

    public void GoBack()
    {
        RunOnUi(() =>
        {
            if (_disposed || _webView == null) return;
            try
            {
                if (WebView2Api.GetCanGoBack(_webView)) WebView2Api.GoBack(_webView);
            }
            catch (Exception ex)
            {
                PluginLog.Debug("WebView2", "WebView2 后退失败: " + ex.Message);
            }
        });
    }

    public void GoForward()
    {
        RunOnUi(() =>
        {
            if (_disposed || _webView == null) return;
            try
            {
                if (WebView2Api.GetCanGoForward(_webView)) WebView2Api.GoForward(_webView);
            }
            catch (Exception ex)
            {
                PluginLog.Debug("WebView2", "WebView2 前进失败: " + ex.Message);
            }
        });
    }

    public void Reload()
    {
        RunOnUi(() =>
        {
            if (_disposed) return;
            try
            {
                if (_core != null) WebView2Api.ReloadCore(_core);
            }
            catch (Exception ex)
            {
                PluginLog.Debug("WebView2", "WebView2 刷新失败: " + ex.Message);
            }
        });
    }

    public void ExecuteScript(string script)
    {
        if (string.IsNullOrEmpty(script)) return;
        RunOnUi(() => { _ = ExecuteScriptOnUiAsync(script); });
    }

    public Task<JavascriptResponse> EvaluateScript(string script)
    {
        var response = new JavascriptResponse { Success = true };
        if (string.IsNullOrEmpty(script)) return Task.FromResult(response);

        var completion = new TaskCompletionSource<JavascriptResponse>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var scheduled = RunOnUi(async () =>
        {
            try
            {
                if (!_disposed && _core == null) await _ready.Task.ConfigureAwait(true);
                if (_disposed || _core == null)
                {
                    response.Success = false;
                    response.Message = "WebView2 is not initialized";
                }
                else
                {
                    response.Result = await WebView2Api.ExecuteScriptAsync(_core, script).ConfigureAwait(true);
                }
            }
            catch (Exception ex)
            {
                response.Success = false;
                response.Message = ex.Message;
            }

            completion.TrySetResult(response);
        });

        if (!scheduled) completion.TrySetResult(response);
        return completion.Task;
    }

    private async Task ExecuteScriptOnUiAsync(string script)
    {
        try
        {
            if (_disposed) return;
            if (_core == null) await _ready.Task.ConfigureAwait(true);
            if (_disposed || _core == null) return;
            await WebView2Api.ExecuteScriptAsync(_core, script).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "WebView2 脚本执行失败: " + ex.Message);
        }
    }

    private bool RunOnUi(Action action)
    {
        if (_disposed || action == null) return false;
        if (_dispatcher.CheckAccess())
        {
            InvokeSafely(action);
            return !_disposed;
        }

        try
        {
            _dispatcher.BeginInvoke(new Action(() => InvokeSafely(action)), DispatcherPriority.Normal);
            return true;
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "调度到 UI 线程失败: " + ex.Message);
            return false;
        }
    }

    private static void InvokeSafely(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "WebView2 UI 回调异常: " + ex.Message);
        }
    }

    private void OnBrowserLoaded(object sender, RoutedEventArgs e)
    {
        if (_disposed || _loaded) return;
        _loaded = true;

        try
        {
            AttachWebView();
        }
        catch (Exception ex)
        {
            Fail("无法创建 WebView2 控件: " + ex.Message);
        }
    }

    private void OnBrowserUnloaded(object sender, RoutedEventArgs e)
    {
        if (_disposed || !_loaded) return;
        // hb.d removes the browser before disposing it; CCLiveRoomWin/CustomerService only close
        // their window. Defer cleanup so the host's remove/dispose sequence runs first.
        try
        {
            _dispatcher.BeginInvoke(new Action(Dispose), DispatcherPriority.Background);
        }
        catch
        {
            Dispose();
        }
    }

    private void OnOwnerWindowClosed(object sender, EventArgs e)
    {
        Dispose();
    }

    private void AttachWebView()
    {
        var parent = _browser.Parent as Panel;
        if (parent == null)
        {
            Fail("浏览器父容器不是 Panel，无法放置 WebView2。");
            return;
        }

        _hostPanel = parent;
        _webView = WebView2Api.CreateWebViewControl() as FrameworkElement;
        if (_webView == null)
        {
            Fail("无法创建 WebView2 控件。");
            return;
        }

        _webView.Focusable = true;
        CopyLayout(_browser, _webView);

        _browser.Visibility = Visibility.Collapsed;
        _browser.IsHitTestVisible = false;
        _browser.Focusable = false;

        _hostPanel.Children.Add(_webView);
        _ownerWindow = Window.GetWindow(_browser);
        if (_ownerWindow != null) _ownerWindow.Closed += OnOwnerWindowClosed;

        PluginLog.Debug("WebView2", "已为 " + _browser.GetType().Name + " 挂接 WebView2 控件。");
        _ = InitializeWebViewAsync();
    }

    private static void CopyLayout(FrameworkElement source, FrameworkElement target)
    {
        target.Width = source.Width;
        target.Height = source.Height;
        target.MinWidth = source.MinWidth;
        target.MinHeight = source.MinHeight;
        target.MaxWidth = source.MaxWidth;
        target.MaxHeight = source.MaxHeight;
        target.Margin = source.Margin;
        target.HorizontalAlignment = source.HorizontalAlignment;
        target.VerticalAlignment = source.VerticalAlignment;
        target.FlowDirection = source.FlowDirection;
        target.LayoutTransform = source.LayoutTransform;

        if (source is UIElement sourceElement && target is UIElement targetElement)
        {
            targetElement.Opacity = sourceElement.Opacity;
        }

        Grid.SetRow(target, Grid.GetRow(source));
        Grid.SetColumn(target, Grid.GetColumn(source));
        Grid.SetRowSpan(target, Grid.GetRowSpan(source));
        Grid.SetColumnSpan(target, Grid.GetColumnSpan(source));
        Panel.SetZIndex(target, Panel.GetZIndex(source));
        target.Visibility = Visibility.Visible;
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            _webViewSubscriptions.Add(WebView2Api.SubscribeEvent(_webView,
                "CoreWebView2InitializationCompleted", this, nameof(OnCoreWebView2InitializationCompleted)));
            _environment = await WebView2EnvironmentProvider.GetAsync();
            if (_disposed) return;

            await WebView2Api.EnsureCoreWebView2Async(_webView, _environment);
            if (_disposed) return;

            var core = WebView2Api.GetCoreWebView2(_webView);
            if (core == null) throw new InvalidOperationException("EnsureCoreWebView2Async 未返回 CoreWebView2。");
            _core = core;

            ConfigureSettings(WebView2Api.GetCoreSettings(core));
            SubscribeCoreEvents(core);
            WebView2Api.AddWebResourceRequestedFilter(core);

            // Bridge/document script must be installed before the first navigation so H5 sees
            // window.cefsharpBridge at document start.
            await WebView2Api.AddScriptToExecuteOnDocumentCreatedAsync(core, WebView2Scripts.DocumentStartScript);
            if (_disposed) return;

            MarkBrowserInitialized();

            var target = _pendingUrl;
            _pendingUrl = null;
            if (string.IsNullOrWhiteSpace(target)) target = _browser.Address;
            if (!string.IsNullOrWhiteSpace(target)) NavigateNow(target);
            _ready.TrySetResult(true);
        }
        catch (Exception ex)
        {
            Fail("WebView2 初始化异常: " + ex.Message);
        }
    }

    private static void ConfigureSettings(object settings)
    {
        WebView2Api.SetSetting(settings, "AreDefaultContextMenusEnabled", true);
        WebView2Api.SetSetting(settings, "AreDevToolsEnabled", true);
        WebView2Api.SetSetting(settings, "AreBrowserAcceleratorKeysEnabled", true);
        WebView2Api.SetSetting(settings, "IsWebMessageEnabled", true);
        WebView2Api.SetSetting(settings, "AreHostObjectsAllowed", false);
        // The host's CEF JsDialogHandler suppresses alert/confirm/prompt.
        WebView2Api.SetSetting(settings, "AreDefaultScriptDialogsEnabled", false);
        WebView2Api.SetSetting(settings, "IsStatusBarEnabled", false);
    }

    private void MarkBrowserInitialized()
    {
        try
        {
            _events.SetUrl(_browser.Address ?? string.Empty);
            _browser.SetCurrentValue(ChromiumWebBrowser.IsBrowserInitializedProperty, true);
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "设置浏览器初始化状态失败: " + ex.Message);
        }
    }

    private void SubscribeCoreEvents(object core)
    {
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "NavigationStarting", this,
            nameof(OnNavigationStarting)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "NavigationCompleted", this,
            nameof(OnNavigationCompleted)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "SourceChanged", this, nameof(OnSourceChanged)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "HistoryChanged", this, nameof(OnHistoryChanged)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "NewWindowRequested", this,
            nameof(OnNewWindowRequested)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "WebMessageReceived", this,
            nameof(OnWebMessageReceived)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "WebResourceRequested", this,
            nameof(OnWebResourceRequested)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "ContextMenuRequested", this,
            nameof(OnContextMenuRequested)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "ContainsFullScreenElementChanged", this,
            nameof(OnContainsFullScreenElementChanged)));
        _coreSubscriptions.Add(WebView2Api.SubscribeEvent(core, "ProcessFailed", this, nameof(OnProcessFailed)));
    }

    private void UnsubscribeCoreEvents()
    {
        DisposeSubscriptions(_coreSubscriptions);
    }

    private void OnCoreWebView2InitializationCompleted(object sender, object e)
    {
        if (!(bool)WebView2Api.GetProperty(e, "IsSuccess"))
        {
            var exception = WebView2Api.GetProperty(e, "InitializationException") as Exception;
            PluginLog.Error("WebView2", "CoreWebView2 初始化未成功: " +
                                        (exception == null ? "unknown error" : exception.Message));
        }
    }

    private void NavigateNow(string url)
    {
        if (_disposed || _core == null || string.IsNullOrWhiteSpace(url)) return;
        try
        {
            _navigatingUrl = url;
            _events.SetUrl(url);
            _pendingUrl = null;
            WebView2Api.Navigate(_core, url);
            PluginLog.Debug("WebView2", "导航到 " + SafeUrl(url));
        }
        catch (Exception ex)
        {
            PluginLog.Error("WebView2", ex, "WebView2 导航失败: " + SafeUrl(url));
        }
    }

    private void OnNavigationStarting(object sender, object e)
    {
        if (_disposed) return;
        _navigatingUrl = (string)WebView2Api.GetProperty(e, "Uri") ?? string.Empty;
        _events.SetUrl(_navigatingUrl);
        UpdateHistoryAndLoading(true);
    }

    private void OnNavigationCompleted(object sender, object e)
    {
        if (_disposed) return;
        var url = string.Empty;
        try
        {
            url = WebView2Api.GetCoreSource(_core);
        }
        catch
        {
            // Fall back to the last navigation URI below.
        }

        if (string.IsNullOrWhiteSpace(url)) url = _navigatingUrl;
        UpdateBrowserAddress(url);
        _events.SetUrl(url);
        UpdateHistory();

        if ((bool)WebView2Api.GetProperty(e, "IsSuccess"))
        {
            var statusCode = 0;
            try
            {
                statusCode = Convert.ToInt32(WebView2Api.GetProperty(e, "HttpStatusCode"));
            }
            catch
            {
                // Older/edge runtimes may not expose a status code for all navigation types.
            }

            RaiseBrowserEvent("FrameLoadEnd", new FrameLoadEndEventArgs(_events.Browser, _events.Frame, statusCode));
        }
        else
        {
            var webErrorStatus = WebView2Api.GetProperty(e, "WebErrorStatus");
            var errorCode = MapErrorCode(webErrorStatus);
            RaiseBrowserEvent("LoadError",
                new LoadErrorEventArgs(_events.Browser, _events.Frame, errorCode,
                    Convert.ToString(webErrorStatus) ?? string.Empty, url));
        }

        UpdateHistoryAndLoading(false);
    }

    private void OnSourceChanged(object sender, object e)
    {
        if (_disposed) return;
        string url;
        try
        {
            url = WebView2Api.GetCoreSource(_core);
        }
        catch
        {
            url = null;
        }

        if (!string.IsNullOrWhiteSpace(url)) UpdateBrowserAddress(url);
    }

    private void OnHistoryChanged(object sender, object e)
    {
        if (_disposed) return;
        UpdateHistory();
    }

    private void UpdateBrowserAddress(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        _events.SetUrl(url);
        try
        {
            if (string.Equals(_browser.Address, url, StringComparison.Ordinal)) return;
            // The host overrides OnAddressChanged and only raises its custom address event; it
            // deliberately does not navigate from Address. SetCurrentValue preserves any binding.
            _browser.SetCurrentValue(ChromiumWebBrowser.AddressProperty, url);
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "更新浏览器地址失败: " + ex.Message);
        }
    }

    private void UpdateHistory()
    {
        bool canGoBack = false;
        bool canGoForward = false;
        try
        {
            if (_webView != null)
            {
                canGoBack = WebView2Api.GetCanGoBack(_webView);
                canGoForward = WebView2Api.GetCanGoForward(_webView);
            }
        }
        catch
        {
            // Keep false when the control is not ready.
        }

        _events.SetHistory(canGoBack, canGoForward, false);
        try
        {
            _browser.SetCurrentValue(ChromiumWebBrowser.CanGoBackProperty, canGoBack);
            _browser.SetCurrentValue(ChromiumWebBrowser.CanGoForwardProperty, canGoForward);
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "更新前进/后退状态失败: " + ex.Message);
        }
    }

    private void UpdateHistoryAndLoading(bool isLoading)
    {
        bool canGoBack = false;
        bool canGoForward = false;
        try
        {
            if (_webView != null)
            {
                canGoBack = WebView2Api.GetCanGoBack(_webView);
                canGoForward = WebView2Api.GetCanGoForward(_webView);
                _browser.SetCurrentValue(ChromiumWebBrowser.IsLoadingProperty, isLoading);
                _browser.SetCurrentValue(ChromiumWebBrowser.CanGoBackProperty, canGoBack);
                _browser.SetCurrentValue(ChromiumWebBrowser.CanGoForwardProperty, canGoForward);
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "更新加载状态失败: " + ex.Message);
        }

        _events.SetHistory(canGoBack, canGoForward, isLoading);
        RaiseBrowserEvent("LoadingStateChanged",
            new LoadingStateChangedEventArgs(_events.Browser, canGoBack, canGoForward, isLoading));
    }

    private void RaiseBrowserEvent(string eventName, EventArgs args)
    {
        try
        {
            FieldInfo field = null;
            for (var type = typeof(ChromiumWebBrowser); type != null && field == null; type = type.BaseType)
            {
                field = type.GetField(eventName,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            }

            var handlers = field?.GetValue(_browser) as Delegate;
            if (handlers == null) return;
            foreach (var handler in handlers.GetInvocationList())
            {
                try
                {
                    handler.DynamicInvoke(_browser, args);
                }
                catch (Exception ex)
                {
                    var inner = ex is TargetInvocationException tie && tie.InnerException != null
                        ? tie.InnerException
                        : ex;
                    PluginLog.Debug("WebView2", "宿主事件处理器异常 " + eventName + ": " + inner.Message);
                }
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "触发宿主事件失败 " + eventName + ": " + ex.Message);
        }
    }

    private void OnNewWindowRequested(object sender, object e)
    {
        if (_disposed) return;
        WebView2Api.SetProperty(e, "Handled", true);
        var url = (string)WebView2Api.GetProperty(e, "Uri") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(url)) return;

        var navigateCurrent = WebView2HostContract.InvokePopupPolicy(_browser, url);
        if (navigateCurrent) NavigateNow(url);
    }

    private void OnWebMessageReceived(object sender, object e)
    {
        if (_disposed) return;
        string message;
        try
        {
            message = WebView2Api.TryGetWebMessageAsString(e);
        }
        catch
        {
            // Some other page script posted a non-string web message; ignore it.
            return;
        }

        if (string.IsNullOrEmpty(message) ||
            !message.StartsWith(WebView2Scripts.MessagePrefix, StringComparison.Ordinal))
        {
            return;
        }

        JObject payload;
        try
        {
            payload = JObject.Parse(message.Substring(WebView2Scripts.MessagePrefix.Length));
        }
        catch
        {
            return;
        }

        var method = (string)payload["m"];
        var args = payload["a"] as JArray;
        switch (method)
        {
            case "onAppInit":
            {
                var data = args != null && args.Count > 0 ? (string)args[0] : string.Empty;
                WebView2HostContract.TryInvokeBridge(_browser, "OnAppInit", data ?? string.Empty);
                break;
            }
            case "receiveMessage":
            {
                var content = args != null && args.Count > 0 ? (string)args[0] : string.Empty;
                if (!string.IsNullOrEmpty(content))
                    WebView2HostContract.TryInvokeBridge(_browser, "ReceiveMessage", content);
                break;
            }
            case "devtools":
                OpenDevTools();
                break;
        }
    }

    private void OnWebResourceRequested(object sender, object e)
    {
        if (_disposed) return;
        WebView2ResourceInterceptor.TryCreateResponse(_environment, e);
    }

    private void OnContextMenuRequested(object sender, object e)
    {
        if (_disposed || _environment == null) return;

        // Default WebView2 menus include Inspect (检查) while DevTools is enabled. Ensure an Inspect
        // entry exists even if a runtime/localization does not provide one.
        try
        {
            var menuItems = WebView2Api.GetContextMenuItems(e);
            var menuItemCount = WebView2Api.GetContextMenuItemCount(menuItems);
            for (var i = 0; i < menuItemCount; i++)
            {
                var item = WebView2Api.GetContextMenuItemAt(menuItems, i);
                var name = WebView2Api.GetContextMenuItemName(item);
                var label = WebView2Api.GetContextMenuItemLabel(item);
                if (name.IndexOf("inspect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    label.IndexOf("inspect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    label.IndexOf("检查", StringComparison.Ordinal) >= 0)
                {
                    return;
                }
            }

            var inspectItem = WebView2Api.CreateContextMenuItem(_environment, "检查元素 (DevTools)", null);
            if (inspectItem != null)
            {
                WebView2Api.SubscribeEvent(inspectItem, "CustomItemSelected", this,
                    nameof(OnInspectMenuItemSelected));
                WebView2Api.AddContextMenuItem(menuItems, inspectItem);
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "附加检查元素菜单失败: " + ex.Message);
        }
    }

    private void OnInspectMenuItemSelected(object sender, object e)
    {
        OpenDevTools();
    }

    private void OpenDevTools()
    {
        if (_disposed || _core == null) return;
        var now = DateTime.UtcNow;
        if ((now - _lastDevToolsRequestUtc).TotalMilliseconds < 500) return;
        _lastDevToolsRequestUtc = now;
        try
        {
            WebView2Api.OpenDevTools(_core);
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "打开 DevTools 失败: " + ex.Message);
        }
    }

    private void OnContainsFullScreenElementChanged(object sender, object e)
    {
        if (_disposed) return;
        try
        {
            var fullscreen = WebView2Api.GetContainsFullScreenElement(_core);
            var displayHandler = _browser.DisplayHandler;
            if (displayHandler != null)
            {
                displayHandler.OnFullscreenModeChange((IWebBrowser)_browser, _events.Browser, fullscreen);
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "全屏状态转发失败: " + ex.Message);
        }
    }

    private void OnProcessFailed(object sender, object e)
    {
        PluginLog.Error("WebView2", "WebView2 浏览器进程异常: " +
                                    WebView2Api.GetProperty(e, "ProcessFailedKind"));
    }

    private static CefErrorCode MapErrorCode(object status)
    {
        switch (status == null ? string.Empty : status.ToString())
        {
            case "OperationCanceled": return CefErrorCode.Aborted;
            case "Timeout": return CefErrorCode.TimedOut;
            case "ConnectionAborted": return CefErrorCode.ConnectionAborted;
            case "ConnectionReset": return CefErrorCode.ConnectionReset;
            case "CannotConnect": return CefErrorCode.ConnectionRefused;
            case "HostNameNotResolved": return CefErrorCode.NameNotResolved;
            case "Disconnected":
            case "ServerUnreachable": return CefErrorCode.ConnectionFailed;
            default: return CefErrorCode.Failed;
        }
    }

    private static string SafeUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;
        try
        {
            return new Uri(url).GetLeftPart(UriPartial.Path);
        }
        catch
        {
            return "<invalid-url>";
        }
    }

    private void Fail(string message)
    {
        if (_disposed) return;
        PluginLog.Error("WebView2", message);
        _ready.TrySetResult(false);

        if (!_dispatcher.CheckAccess())
        {
            try
            {
                _dispatcher.BeginInvoke(new Action(() => Fail(message)));
            }
            catch
            {
                // Nothing else can be done from a shutting-down background thread.
            }

            return;
        }

        try
        {
            if (_webView != null)
            {
                DisposeSubscriptions(_webViewSubscriptions);

                _hostPanel?.Children.Remove(_webView);
                try
                {
                    WebView2Api.DisposeWebView(_webView);
                }
                catch
                {
                    // Best effort only.
                }

                _webView = null;
            }
            UnsubscribeCoreEvents();

            if (_hostPanel != null && _errorView == null)
            {
                var text = new TextBlock
                {
                    Text = "WebView2 浏览器内核初始化失败，网页暂时无法显示。\r\n" +
                           "请在设置中关闭“使用 WebView2 浏览器内核”后重启启动器，或安装/修复 Microsoft Edge WebView2 Runtime。\r\n\r\n" +
                           message,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(24),
                    Foreground = Brushes.DimGray,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    MaxWidth = 720
                };
                _errorView = new Border
                {
                    Background = Brushes.White,
                    Child = text
                };
                CopyLayout(_browser, _errorView);
                _hostPanel.Children.Add(_errorView);
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "显示 WebView2 错误页失败: " + ex.Message);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (!_dispatcher.CheckAccess())
        {
            if (_disposeScheduled) return;
            _disposeScheduled = true;
            try
            {
                _dispatcher.BeginInvoke(new Action(Dispose), DispatcherPriority.Send);
            }
            catch
            {
                _disposeScheduled = false;
            }

            return;
        }

        if (_disposed) return;
        _disposed = true;
        _ready.TrySetResult(false);
        try
        {
            _browser.Loaded -= OnBrowserLoaded;
            _browser.Unloaded -= OnBrowserUnloaded;
            if (_ownerWindow != null) _ownerWindow.Closed -= OnOwnerWindowClosed;
        }
        catch
        {
            // Best effort.
        }

        UnsubscribeCoreEvents();
        DisposeSubscriptions(_webViewSubscriptions);

        try
        {
            if (_errorView != null) _hostPanel?.Children.Remove(_errorView);
        }
        catch
        {
            // Best effort.
        }

        try
        {
            if (_webView != null)
            {
                _hostPanel?.Children.Remove(_webView);
                WebView2Api.DisposeWebView(_webView);
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "释放 WebView2 控件异常: " + ex.Message);
        }

        _errorView = null;
        _webView = null;
        _core = null;
        _environment = null;
        _hostPanel = null;
        _ownerWindow = null;
        _loaded = false;
    }

    private static void DisposeSubscriptions(List<IDisposable> subscriptions)
    {
        foreach (var subscription in subscriptions)
        {
            try
            {
                subscription.Dispose();
            }
            catch (Exception ex)
            {
                PluginLog.Debug("WebView2", "退订 WebView2 事件失败: " + ex.Message);
            }
        }

        subscriptions.Clear();
    }
}
