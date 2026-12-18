using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using Mcl.Core.Dotnetdetour.Utilities.Native;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Process-wide state for the optional WebView2 browser backend. Mcl.Core has no compile-time
///     reference to the WebView2 SDK, so touching this class never triggers external assembly probing.
/// </summary>
internal static class WebView2Runtime
{
    private static volatile bool _isActive;
    private static string _runtimeVersion;

    public static bool IsActive => _isActive;
    public static string RuntimeVersion => _runtimeVersion;

    /// <summary>
    ///     Reads the config and, when WebView2 is enabled, validates the embedded SDK + installed
    ///     Evergreen Runtime before any hook is installed. On failure the CefSharp hooks remain enabled,
    ///     so the launcher continues with CEF instead of half-switching backends.
    ///     Must run from the module initializer, before the host's InitMpay call installs hooks.
    /// </summary>
    public static void InitializeFromConfig()
    {
        if (!WpfConfig.UseWebView2) return;

        try
        {
            if (!EmbeddedNativeLibrary.TryEnsureLoaded(WebView2Sdk.LoaderFileName, out var loaderError))
            {
                PluginLog.Warn("WebView2",
                    "WebView2 已启用但加载器初始化失败，将回退到 CefSharp 浏览器内核: " + loaderError);
                return;
            }

            // 1. Extract the embedded Core/Wpf assemblies into a per-content cache and load them
            //    through the LoadFrom context. Mcl.Core has no metadata references to WebView2, so
            //    the CLR never probes the launcher directory or an external copy.
            WebView2Sdk.LoadManagedAssemblies();

            // 2. Evergreen Runtime check. WebView2 Runtime is a separate Microsoft component and is
            //    not redistributed with Mcl.Core.dll; a missing/blocked runtime must fall back to CEF.
            string version;
            try
            {
                version = WebView2Api.GetAvailableBrowserVersion();
            }
            catch (Exception ex)
            {
                PluginLog.Warn("WebView2",
                    "WebView2 已启用但系统 WebView2 Runtime 不可用，将回退到 CefSharp 浏览器内核: " + ex.Message);
                return;
            }

            if (string.IsNullOrWhiteSpace(version))
            {
                PluginLog.Warn("WebView2",
                    "WebView2 已启用但未找到系统 WebView2 Runtime，将回退到 CefSharp 浏览器内核。");
                return;
            }

            // 3. Make sure CefSharp.Wpf/CefSharp are in the assembly snapshot used by MethodHook, so the
            //    browser hooks are installed immediately at InitMpay instead of waiting for AssemblyLoad.
            //    Loading these assemblies alone does not initialize CEF (the host does that in ChromeBrowser.c).
            EnsureAssemblyLoaded("CefSharp.Wpf");
            EnsureAssemblyLoaded("CefSharp");

            _runtimeVersion = version;
            _isActive = true;

            PluginLog.Info("WebView2",
                "WebView2 浏览器内核已启用 (SDK " + WebView2Sdk.SdkVersion + ", Runtime " + version +
                "); CefSharp 初始化将被跳过，重启启动器后生效。");
        }
        catch (Exception ex)
        {
            PluginLog.Warn("WebView2", "WebView2 初始化失败，将回退到 CefSharp 浏览器内核: " + ex.Message);
        }
    }

    private static void EnsureAssemblyLoaded(string simpleName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (string.Equals(assembly.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                return;
        }

        try
        {
            Assembly.Load(simpleName);
        }
        catch (Exception ex)
        {
            // MethodHook keeps unresolved hooks pending and retries on AssemblyLoad.
            PluginLog.Debug("WebView2", "预加载程序集失败 " + simpleName + ": " + ex.Message);
        }
    }
}

/// <summary>
///     Loads the embedded Microsoft.Web.WebView2 managed assemblies from Mcl.Core.dll resources.
///     They are extracted to a content-addressed cache and loaded with <see cref="Assembly.UnsafeLoadFrom"/>
///     in the LoadFrom context, so Wpf binds to the embedded Core even when another copy exists next
///     to the launcher. The native x86 loader is extracted by <see cref="EmbeddedNativeLibrary"/>.
/// </summary>
internal static class WebView2Sdk
{
    public const string SdkVersion = "1.0.4402.50";
    public const string LoaderFileName = "WebView2Loader.dll";

    private const string CoreAssemblyName = "Microsoft.Web.WebView2.Core";
    private const string WpfAssemblyName = "Microsoft.Web.WebView2.Wpf";
    private const string CoreResourceName = "Mcl.Core.Resources.WebView2.Microsoft.Web.WebView2.Core.dll";
    private const string WpfResourceName = "Mcl.Core.Resources.WebView2.Microsoft.Web.WebView2.Wpf.dll";

    private static readonly object Gate = new object();
    private static bool _loaded;

    /// <summary>Loads the embedded managed SDK assemblies (idempotent).</summary>
    public static void LoadManagedAssemblies()
    {
        lock (Gate)
        {
            if (_loaded) return;

            var coreBytes = ReadResource(CoreResourceName);
            var wpfBytes = ReadResource(WpfResourceName);
            var cacheDirectory = EnsureCacheDirectory(coreBytes, wpfBytes);
            var corePath = Path.Combine(cacheDirectory, CoreAssemblyName + ".dll");
            var wpfPath = Path.Combine(cacheDirectory, WpfAssemblyName + ".dll");

            // Core must be loaded first: Wpf's strong reference to Core then resolves through the
            // LoadFrom context to the embedded copy instead of probing the launcher directory.
            var coreAssembly = Assembly.UnsafeLoadFrom(corePath);
            var wpfAssembly = Assembly.UnsafeLoadFrom(wpfPath);
            AssertLoadedFrom(coreAssembly, corePath, CoreAssemblyName);
            AssertLoadedFrom(wpfAssembly, wpfPath, WpfAssemblyName);

            WebView2Api.Initialize(coreAssembly, wpfAssembly);
            _loaded = true;
        }
    }

    private static string EnsureCacheDirectory(byte[] coreBytes, byte[] wpfBytes)
    {
        var coreHash = ComputeSha256Hex(coreBytes);
        var wpfHash = ComputeSha256Hex(wpfBytes);
        var pairHash = ComputeSha256Hex(Encoding.UTF8.GetBytes(coreHash + ":" + wpfHash));

        foreach (var root in GetCacheRoots())
        {
            var primary = Path.Combine(root, pairHash);
            if (TryWriteAssemblies(primary, coreBytes, coreHash, wpfBytes, wpfHash)) return primary;

            var fallback = Path.Combine(root, pairHash + "-" + Guid.NewGuid().ToString("N"));
            if (TryWriteAssemblies(fallback, coreBytes, coreHash, wpfBytes, wpfHash)) return fallback;
        }

        throw new IOException("Unable to extract embedded WebView2 SDK assemblies to a writable cache.");
    }

    private static IEnumerable<string> GetCacheRoots()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrEmpty(local))
            yield return Path.Combine(local, "Mcl.Core", "webview2");
        yield return Path.Combine(Path.GetTempPath(), "Mcl.Core", "webview2");
    }

    private static bool TryWriteAssemblies(string directory, byte[] coreBytes, string coreHash,
        byte[] wpfBytes, string wpfHash)
    {
        try
        {
            Directory.CreateDirectory(directory);
            WriteIfChanged(Path.Combine(directory, CoreAssemblyName + ".dll"), coreBytes, coreHash);
            WriteIfChanged(Path.Combine(directory, WpfAssemblyName + ".dll"), wpfBytes, wpfHash);
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void WriteIfChanged(string path, byte[] bytes, string expectedHash)
    {
        if (File.Exists(path))
        {
            try
            {
                var existing = File.ReadAllBytes(path);
                if (existing.Length == bytes.Length && ComputeSha256Hex(existing) == expectedHash) return;
            }
            catch (IOException)
            {
                // Fall through and try to replace the file.
            }
            catch (UnauthorizedAccessException)
            {
                // Fall through and try to replace the file.
            }
        }

        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }
        finally
        {
            try
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            catch (IOException)
            {
                // A leftover temporary file is harmless.
            }
            catch (UnauthorizedAccessException)
            {
                // A leftover temporary file is harmless.
            }
        }
    }

    private static void AssertLoadedFrom(Assembly assembly, string expectedPath, string expectedSimpleName)
    {
        if (assembly == null ||
            !string.Equals(assembly.GetName().Name, expectedSimpleName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Unexpected embedded WebView2 assembly identity: " + expectedSimpleName);
        }

        var location = assembly.Location;
        if (string.IsNullOrEmpty(location) ||
            !string.Equals(Path.GetFullPath(location), Path.GetFullPath(expectedPath), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "WebView2 assembly was not loaded from the embedded cache: " +
                (string.IsNullOrEmpty(location) ? "<none>" : location));
        }
    }

    private static byte[] ReadResource(string resourceName)
    {
        using (var stream = typeof(WebView2Sdk).Assembly.GetManifestResourceStream(resourceName))
        {
            if (stream == null)
                throw new InvalidOperationException("Embedded resource '" + resourceName + "' is missing.");

            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
    }

    private static string ComputeSha256Hex(byte[] bytes)
    {
        using (var sha256 = SHA256.Create())
        {
            var hash = sha256.ComputeHash(bytes);
            var builder = new StringBuilder(hash.Length * 2);
            foreach (var value in hash) builder.Append(value.ToString("x2"));
            return builder.ToString();
        }
    }
}
