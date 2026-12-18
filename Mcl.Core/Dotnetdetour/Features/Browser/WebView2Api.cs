using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Late-bound access to the embedded Microsoft.Web.WebView2 assemblies. Mcl.Core intentionally
///     has no compile-time reference to the SDK: the CLR probes the launcher directory before it
///     raises AssemblyResolve, so reflection is what guarantees that external copies are never used.
/// </summary>
internal static class WebView2Api
{
    private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

    private static Type _environmentType;
    private static Type _optionsType;
    private static Type _schemeType;
    private static Type _coreType;
    private static Type _settingsType;
    private static Type _contextMenuItemType;
    private static Type _webMessageArgsType;

    private static MethodInfo _getAvailableBrowserVersion;
    private static MethodInfo _createEnvironmentAsync;
    private static PropertyInfo _browserVersionString;
    private static MethodInfo _createWebResourceResponse;
    private static MethodInfo _createContextMenuItem;
    private static ConstructorInfo _optionsConstructor;
    private static ConstructorInfo _schemeConstructor;
    private static PropertyInfo _schemeTreatAsSecure;
    private static PropertyInfo _schemeHasAuthorityComponent;
    private static PropertyInfo _schemeAllowedOrigins;
    private static ConstructorInfo _webViewConstructor;
    private static MethodInfo _ensureCoreWebView2Async;
    private static PropertyInfo _webViewCore;
    private static PropertyInfo _webViewCanGoBack;
    private static PropertyInfo _webViewCanGoForward;
    private static MethodInfo _webViewGoBack;
    private static MethodInfo _webViewGoForward;
    private static PropertyInfo _coreSettings;
    private static PropertyInfo _coreSource;
    private static PropertyInfo _coreContainsFullScreenElement;
    private static MethodInfo _coreNavigate;
    private static MethodInfo _coreReload;
    private static MethodInfo _coreOpenDevToolsWindow;
    private static MethodInfo _coreExecuteScriptAsync;
    private static MethodInfo _coreAddScriptToExecuteOnDocumentCreatedAsync;
    private static MethodInfo _coreAddWebResourceRequestedFilter;
    private static MethodInfo _webMessageTryGetString;
    private static PropertyInfo _contextMenuItemName;
    private static PropertyInfo _contextMenuItemLabel;
    private static MethodInfo _menuItemsAdd;
    private static PropertyInfo _menuItemsCount;
    private static PropertyInfo _menuItemsItem;
    private static object _webResourceContextAll;
    private static object _requestSourceKindsAll;
    private static object _contextMenuItemKindCommand;

    private static readonly Dictionary<string, PropertyInfo> SettingsProperties =
        new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);

    public static void Initialize(Assembly coreAssembly, Assembly wpfAssembly)
    {
        if (coreAssembly == null) throw new ArgumentNullException(nameof(coreAssembly));
        if (wpfAssembly == null) throw new ArgumentNullException(nameof(wpfAssembly));

        _environmentType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2Environment");
        _optionsType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions");
        _schemeType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2CustomSchemeRegistration");
        _coreType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2");
        _settingsType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2Settings");
        _contextMenuItemType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2ContextMenuItem");
        _webMessageArgsType =
            RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs");
        var webViewType = RequireType(wpfAssembly, "Microsoft.Web.WebView2.Wpf.WebView2");
        var webResourceContextType =
            RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2WebResourceContext");
        var requestSourceKindsType =
            RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2WebResourceRequestSourceKinds");
        var contextMenuItemKindType =
            RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2ContextMenuItemKind");

        // Environment/options members.
        _getAvailableBrowserVersion = RequireMethod(_environmentType, true, "GetAvailableBrowserVersionString",
            typeof(string));
        _createEnvironmentAsync = RequireMethod(_environmentType, true, "CreateAsync",
            typeof(string), typeof(string), _optionsType);
        _browserVersionString = RequireProperty(_environmentType, "BrowserVersionString");
        _createWebResourceResponse = RequireMethod(_environmentType, false, "CreateWebResourceResponse",
            typeof(Stream), typeof(int), typeof(string), typeof(string));
        _createContextMenuItem = RequireMethod(_environmentType, false, "CreateContextMenuItem",
            typeof(string), typeof(Stream), contextMenuItemKindType);

        _optionsConstructor = RequireConstructor(_optionsType, typeof(string), typeof(string), typeof(string),
            typeof(bool), typeof(List<>).MakeGenericType(_schemeType));
        _schemeConstructor = RequireConstructor(_schemeType, typeof(string));
        _schemeTreatAsSecure = RequireWritableProperty(_schemeType, "TreatAsSecure");
        _schemeHasAuthorityComponent = RequireWritableProperty(_schemeType, "HasAuthorityComponent");
        _schemeAllowedOrigins = RequireWritableProperty(_schemeType, "AllowedOrigins");

        // WPF control and its events.
        _webViewConstructor = RequireConstructor(webViewType);
        _ensureCoreWebView2Async = RequireMethod(webViewType, false, "EnsureCoreWebView2Async", _environmentType);
        _webViewCore = RequireProperty(webViewType, "CoreWebView2");
        _webViewCanGoBack = RequireProperty(webViewType, "CanGoBack");
        _webViewCanGoForward = RequireProperty(webViewType, "CanGoForward");
        _webViewGoBack = RequireMethod(webViewType, false, "GoBack");
        _webViewGoForward = RequireMethod(webViewType, false, "GoForward");
        RequireEvent(webViewType, "CoreWebView2InitializationCompleted");

        // Core view members and events.
        _coreSettings = RequireProperty(_coreType, "Settings");
        _coreSource = RequireProperty(_coreType, "Source");
        _coreContainsFullScreenElement = RequireProperty(_coreType, "ContainsFullScreenElement");
        _coreNavigate = RequireMethod(_coreType, false, "Navigate", typeof(string));
        _coreReload = RequireMethod(_coreType, false, "Reload");
        _coreOpenDevToolsWindow = RequireMethod(_coreType, false, "OpenDevToolsWindow");
        _coreExecuteScriptAsync = RequireMethod(_coreType, false, "ExecuteScriptAsync", typeof(string));
        _coreAddScriptToExecuteOnDocumentCreatedAsync = RequireMethod(_coreType, false,
            "AddScriptToExecuteOnDocumentCreatedAsync", typeof(string));
        _coreAddWebResourceRequestedFilter = RequireMethod(_coreType, false, "AddWebResourceRequestedFilter",
            typeof(string), webResourceContextType, requestSourceKindsType);
        foreach (var eventName in new[]
                 {
                     "NavigationStarting", "NavigationCompleted", "SourceChanged", "HistoryChanged",
                     "NewWindowRequested", "WebMessageReceived", "WebResourceRequested", "ContextMenuRequested",
                     "ContainsFullScreenElementChanged", "ProcessFailed"
                 })
        {
            RequireEvent(_coreType, eventName);
        }

        _webMessageTryGetString = RequireMethod(_webMessageArgsType, false, "TryGetWebMessageAsString");

        // Context menu items are exposed as IList<CoreWebView2ContextMenuItem>.
        _contextMenuItemName = RequireProperty(_contextMenuItemType, "Name");
        _contextMenuItemLabel = RequireProperty(_contextMenuItemType, "Label");
        RequireEvent(_contextMenuItemType, "CustomItemSelected");
        var menuItemsType = typeof(IList<>).MakeGenericType(_contextMenuItemType);
        var menuItemsCollectionType = typeof(ICollection<>).MakeGenericType(_contextMenuItemType);
        _menuItemsAdd = RequireMethod(menuItemsCollectionType, false, "Add", _contextMenuItemType);
        _menuItemsCount = RequireProperty(menuItemsCollectionType, "Count");
        _menuItemsItem = RequireProperty(menuItemsType, "Item", typeof(int));

        _webResourceContextAll = ParseEnum(webResourceContextType, "All");
        _requestSourceKindsAll = ParseEnum(requestSourceKindsType, "All");
        _contextMenuItemKindCommand = ParseEnum(contextMenuItemKindType, "Command");

        foreach (var name in new[]
                 {
                     "AreDefaultContextMenusEnabled", "AreDevToolsEnabled", "AreBrowserAcceleratorKeysEnabled",
                     "IsWebMessageEnabled", "AreHostObjectsAllowed", "AreDefaultScriptDialogsEnabled",
                     "IsStatusBarEnabled"
                 })
        {
            SettingsProperties[name] = RequireWritableProperty(_settingsType, name);
        }

        // Validate event-argument members up front so an incompatible SDK falls back to CEF cleanly.
        var eventArgsMembers = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["CoreWebView2InitializationCompletedEventArgs"] = new[] { "IsSuccess", "InitializationException" },
            ["CoreWebView2NavigationStartingEventArgs"] = new[] { "Uri" },
            ["CoreWebView2NavigationCompletedEventArgs"] = new[] { "IsSuccess", "HttpStatusCode", "WebErrorStatus" },
            ["CoreWebView2NewWindowRequestedEventArgs"] = new[] { "Uri", "Handled" },
            ["CoreWebView2WebResourceRequestedEventArgs"] = new[] { "Request", "Response" },
            ["CoreWebView2ContextMenuRequestedEventArgs"] = new[] { "MenuItems" },
            ["CoreWebView2ProcessFailedEventArgs"] = new[] { "ProcessFailedKind" }
        };
        foreach (var item in eventArgsMembers)
        {
            var eventArgsType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core." + item.Key);
            foreach (var member in item.Value) RequireProperty(eventArgsType, member);
        }

        var requestType = RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2WebResourceRequest");
        RequireProperty(requestType, "Uri");
        RequireProperty(requestType, "Method");
        RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2SourceChangedEventArgs");
        RequireWritableProperty(
            RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs"),
            "Handled");
        RequireWritableProperty(
            RequireType(coreAssembly, "Microsoft.Web.WebView2.Core.CoreWebView2WebResourceRequestedEventArgs"),
            "Response");
    }

    public static string GetAvailableBrowserVersion()
    {
        return (string)_getAvailableBrowserVersion.Invoke(null, new object[] { null });
    }

    public static IList CreateSchemeRegistrations(IEnumerable<string> names)
    {
        var listType = typeof(List<>).MakeGenericType(_schemeType);
        var schemes = (IList)Activator.CreateInstance(listType);
        foreach (var name in names)
        {
            var scheme = _schemeConstructor.Invoke(new object[] { name });
            _schemeTreatAsSecure.SetValue(scheme, true, null);
            _schemeHasAuthorityComponent.SetValue(scheme, true, null);
            _schemeAllowedOrigins.SetValue(scheme, new List<string> { "*" }, null);
            schemes.Add(scheme);
        }

        return schemes;
    }

    public static object CreateEnvironmentOptions(string additionalBrowserArguments, string language,
        string targetCompatibleBrowserVersion, bool allowSingleSignOnUsingOSPrimaryAccount, IList schemes)
    {
        return _optionsConstructor.Invoke(new object[]
        {
            additionalBrowserArguments, language, targetCompatibleBrowserVersion,
            allowSingleSignOnUsingOSPrimaryAccount, schemes
        });
    }

    public static async Task<object> CreateEnvironmentAsync(string browserExecutableFolder, string userDataFolder,
        object options)
    {
        var task = (Task)_createEnvironmentAsync.Invoke(null,
            new object[] { browserExecutableFolder, userDataFolder, options });
        await task.ConfigureAwait(false);
        var result = task.GetType().GetProperty("Result", PublicInstance);
        if (result == null) throw new InvalidOperationException("WebView2 CreateAsync did not return a result task.");
        return result.GetValue(task, null);
    }

    public static string GetBrowserVersionString(object environment)
    {
        return (string)_browserVersionString.GetValue(environment, null);
    }

    public static object CreateWebViewControl()
    {
        return _webViewConstructor.Invoke(null);
    }

    public static Task EnsureCoreWebView2Async(object webView, object environment)
    {
        return (Task)_ensureCoreWebView2Async.Invoke(webView, new[] { environment });
    }

    public static object GetCoreWebView2(object webView)
    {
        return _webViewCore.GetValue(webView, null);
    }

    public static bool GetCanGoBack(object webView)
    {
        return (bool)_webViewCanGoBack.GetValue(webView, null);
    }

    public static bool GetCanGoForward(object webView)
    {
        return (bool)_webViewCanGoForward.GetValue(webView, null);
    }

    public static void GoBack(object webView)
    {
        _webViewGoBack.Invoke(webView, null);
    }

    public static void GoForward(object webView)
    {
        _webViewGoForward.Invoke(webView, null);
    }

    public static void DisposeWebView(object webView)
    {
        if (webView == null) return;
        if (webView is IDisposable disposable)
        {
            disposable.Dispose();
            return;
        }

        var dispose = webView.GetType().GetMethod("Dispose", PublicInstance, null, Type.EmptyTypes, null);
        if (dispose != null) dispose.Invoke(webView, null);
    }

    public static object GetCoreSettings(object core)
    {
        return _coreSettings.GetValue(core, null);
    }

    public static void SetSetting(object settings, string name, bool value)
    {
        if (!SettingsProperties.TryGetValue(name, out var property))
            throw new MissingMemberException(_settingsType.FullName, name);
        property.SetValue(settings, value, null);
    }

    public static string GetCoreSource(object core)
    {
        return core == null ? null : (string)_coreSource.GetValue(core, null);
    }

    public static bool GetContainsFullScreenElement(object core)
    {
        return core != null && (bool)_coreContainsFullScreenElement.GetValue(core, null);
    }

    public static void Navigate(object core, string url)
    {
        _coreNavigate.Invoke(core, new object[] { url });
    }

    public static void ReloadCore(object core)
    {
        _coreReload.Invoke(core, null);
    }

    public static void OpenDevTools(object core)
    {
        _coreOpenDevToolsWindow.Invoke(core, null);
    }

    public static Task<string> ExecuteScriptAsync(object core, string script)
    {
        return (Task<string>)_coreExecuteScriptAsync.Invoke(core, new object[] { script });
    }

    public static Task<string> AddScriptToExecuteOnDocumentCreatedAsync(object core, string script)
    {
        return (Task<string>)_coreAddScriptToExecuteOnDocumentCreatedAsync.Invoke(core, new object[] { script });
    }

    public static void AddWebResourceRequestedFilter(object core)
    {
        _coreAddWebResourceRequestedFilter.Invoke(core,
            new[] { "*", _webResourceContextAll, _requestSourceKindsAll });
    }

    public static void SetWebResourceResponse(object environment, object args, Stream content, int statusCode,
        string reasonPhrase, string headers)
    {
        var response = _createWebResourceResponse.Invoke(environment,
            new object[] { content, statusCode, reasonPhrase, headers });
        SetProperty(args, "Response", response);
    }

    public static string TryGetWebMessageAsString(object args)
    {
        return (string)_webMessageTryGetString.Invoke(args, null);
    }

    public static object CreateContextMenuItem(object environment, string label, Stream iconStream)
    {
        return _createContextMenuItem.Invoke(environment, new object[] { label, iconStream, _contextMenuItemKindCommand });
    }

    public static string GetContextMenuItemName(object item)
    {
        return item == null ? string.Empty : (string)_contextMenuItemName.GetValue(item, null) ?? string.Empty;
    }

    public static string GetContextMenuItemLabel(object item)
    {
        return item == null ? string.Empty : (string)_contextMenuItemLabel.GetValue(item, null) ?? string.Empty;
    }

    public static object GetContextMenuItems(object args)
    {
        return GetProperty(args, "MenuItems");
    }

    public static int GetContextMenuItemCount(object items)
    {
        return items == null ? 0 : (int)_menuItemsCount.GetValue(items, null);
    }

    public static object GetContextMenuItemAt(object items, int index)
    {
        return _menuItemsItem.GetValue(items, new object[] { index });
    }

    public static void AddContextMenuItem(object items, object item)
    {
        _menuItemsAdd.Invoke(items, new object[] { item });
    }

    public static object GetProperty(object target, string name)
    {
        if (target == null) return null;
        var property = target.GetType().GetProperty(name, PublicInstance);
        if (property == null) throw new MissingMemberException(target.GetType().FullName, name);
        return property.GetValue(target, null);
    }

    public static void SetProperty(object target, string name, object value)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        var property = target.GetType().GetProperty(name, PublicInstance);
        if (property == null) throw new MissingMemberException(target.GetType().FullName, name);
        property.SetValue(target, value, null);
    }

    public static IDisposable SubscribeEvent(object target, string eventName, object listener,
        string handlerMethodName)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        if (listener == null) throw new ArgumentNullException(nameof(listener));

        var eventInfo = target.GetType().GetEvent(eventName, PublicInstance);
        if (eventInfo == null) throw new MissingMemberException(target.GetType().FullName, eventName);

        var handlerMethod = listener.GetType().GetMethod(handlerMethodName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (handlerMethod == null)
            throw new MissingMethodException(listener.GetType().FullName, handlerMethodName);

        var handler = Delegate.CreateDelegate(eventInfo.EventHandlerType, listener, handlerMethod);
        eventInfo.AddEventHandler(target, handler);
        return new EventSubscription(eventInfo, target, handler);
    }

    private static Type RequireType(Assembly assembly, string fullName)
    {
        var type = assembly.GetType(fullName, false);
        if (type == null) throw new TypeLoadException("Embedded WebView2 type '" + fullName + "' is missing.");
        return type;
    }

    private static ConstructorInfo RequireConstructor(Type type, params Type[] parameterTypes)
    {
        var constructor = type.GetConstructor(PublicInstance, null, parameterTypes, null);
        if (constructor == null) throw new MissingMethodException(type.FullName, ".ctor");
        return constructor;
    }

    private static MethodInfo RequireMethod(Type type, bool staticMethod, string name, params Type[] parameterTypes)
    {
        var flags = BindingFlags.Public | (staticMethod ? BindingFlags.Static : BindingFlags.Instance);
        var method = type.GetMethod(name, flags, null, parameterTypes, null);
        if (method == null) throw new MissingMethodException(type.FullName, name);
        return method;
    }

    private static PropertyInfo RequireProperty(Type type, string name, params Type[] indexParameterTypes)
    {
        var property = type.GetProperty(name, PublicInstance, null, null, indexParameterTypes, null);
        if (property == null || !property.CanRead) throw new MissingMemberException(type.FullName, name);
        return property;
    }

    private static PropertyInfo RequireWritableProperty(Type type, string name)
    {
        var property = RequireProperty(type, name);
        if (!property.CanWrite) throw new MissingMemberException(type.FullName, name);
        return property;
    }

    private static EventInfo RequireEvent(Type type, string name)
    {
        var eventInfo = type.GetEvent(name, PublicInstance);
        if (eventInfo == null) throw new MissingMemberException(type.FullName, name);
        return eventInfo;
    }

    private static object ParseEnum(Type enumType, string name)
    {
        if (!enumType.IsEnum) throw new InvalidOperationException("Embedded WebView2 type is not an enum: " + enumType.FullName);
        return Enum.Parse(enumType, name);
    }

    private sealed class EventSubscription : IDisposable
    {
        private EventInfo _eventInfo;
        private object _target;
        private Delegate _handler;

        public EventSubscription(EventInfo eventInfo, object target, Delegate handler)
        {
            _eventInfo = eventInfo;
            _target = target;
            _handler = handler;
        }

        public void Dispose()
        {
            var eventInfo = _eventInfo;
            var target = _target;
            var handler = _handler;
            _eventInfo = null;
            _target = null;
            _handler = null;
            if (eventInfo != null && target != null && handler != null)
                eventInfo.RemoveEventHandler(target, handler);
        }
    }
}
