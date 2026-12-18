using System;
using System.IO;
using System.Threading.Tasks;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Creates one WebView2 environment for the process and owns the per-user data folder. All
///     browser surfaces (main page, live room, customer service) share this profile, mirroring the
///     host's single CEF request context.
/// </summary>
internal static class WebView2EnvironmentProvider
{
    private const string BrowserArguments =
        "--autoplay-policy=no-user-gesture-required --no-proxy-server --ignore-certificate-errors";

    private static readonly object Gate = new object();
    private static Task<object> _environmentTask;

    public static Task<object> GetAsync()
    {
        lock (Gate)
        {
            if (_environmentTask == null) _environmentTask = CreateAsync();
            return _environmentTask;
        }
    }

    private static async Task<object> CreateAsync()
    {
        var userDataFolder = ResolveUserDataFolder();
        Directory.CreateDirectory(userDataFolder);

        var schemes = WebView2Api.CreateSchemeRegistrations(new[] { "gif", "pngdown" });
        var options = WebView2Api.CreateEnvironmentOptions(BrowserArguments, "zh-CN", null, false, schemes);

        var environment = await WebView2Api.CreateEnvironmentAsync(null, userDataFolder, options).ConfigureAwait(false);
        var version = WebView2Api.GetBrowserVersionString(environment);
        PluginLog.Info("WebView2",
            "WebView2 环境已创建: Runtime=" + version + ", UserDataFolder=" + userDataFolder);
        return environment;
    }

    private static string ResolveUserDataFolder()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
        var primary = Path.Combine(root, "WPFLauncher", "WebView2");
        try
        {
            Directory.CreateDirectory(primary);
            return primary;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
        {
            var fallback = Path.Combine(Path.GetTempPath(), "WPFLauncher", "WebView2");
            PluginLog.Warn("WebView2", "无法使用本地应用数据目录，改用临时目录: " + ex.Message);
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }
}
