using System;
using System.IO;
using System.Text;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.Features.Browser;

/// <summary>
///     Port of the plugin's CEF resource interception and the host's gif:// / pngdown:// handlers.
///     Returning true means the response has been assigned; false lets WebView2 handle the request.
/// </summary>
internal static class WebView2ResourceInterceptor
{
    private const string EmbeddedChunkResource = "Mcl.Core.Resources.31.c5774a7b.chunk.js";

    private static readonly object Gate = new object();
    private static byte[] _embeddedChunkBytes;

    public static bool TryCreateResponse(object environment, object args)
    {
        if (environment == null || args == null) return false;

        try
        {
            var request = WebView2Api.GetProperty(args, "Request");
            if (request == null) return false;

            var uri = (string)WebView2Api.GetProperty(request, "Uri") ?? string.Empty;
            var method = (string)WebView2Api.GetProperty(request, "Method") ?? "GET";

            if (uri.IndexOf("31.c5774a7b.chunk.js", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var bytes = GetEmbeddedChunkBytes();
                if (bytes != null)
                {
                    WebView2Api.SetWebResourceResponse(environment, args,
                        new MemoryStream(bytes, false), 200, "OK",
                        "Content-Type: application/javascript; charset=utf-8\r\n" +
                        "Access-Control-Allow-Origin: *\r\nCache-Control: no-store\r\n");
                    PluginLog.Debug("WebView2", "已提供嵌入的 31.c5774a7b.chunk.js: " + SafeUrl(uri));
                    return true;
                }
            }

            if (uri.IndexOf("sa-multi-log", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
                {
                    WebView2Api.SetWebResourceResponse(environment, args,
                        new MemoryStream(Array.Empty<byte>(), false), 204, "No Content",
                        "Content-Type: text/plain\r\n" +
                        "Access-Control-Allow-Origin: *\r\n" +
                        "Access-Control-Allow-Methods: POST, GET, OPTIONS\r\n" +
                        "Access-Control-Allow-Headers: *\r\n" +
                        "Access-Control-Max-Age: 86400\r\n");
                }
                else
                {
                    const string json = "{\"code\":0,\"message\":\"正常返回\",\"details\":\"\",\"entity\":null}";
                    WebView2Api.SetWebResourceResponse(environment, args,
                        new MemoryStream(Encoding.UTF8.GetBytes(json), false), 200, "OK",
                        "Content-Type: application/json\r\nserver: nginx\r\nAccess-Control-Allow-Origin: *\r\n");
                }

                return true;
            }

            if (uri.StartsWith("gif://", StringComparison.OrdinalIgnoreCase))
            {
                RespondWithFile(environment, args, uri, true);
                return true;
            }

            if (uri.StartsWith("pngdown://", StringComparison.OrdinalIgnoreCase))
            {
                RespondWithFile(environment, args, uri, false);
                return true;
            }
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "资源拦截处理失败: " + ex.Message);
        }

        return false;
    }

    private static void RespondWithFile(object environment, object args, string uri, bool gif)
    {
        var path = ResolveFilePath(uri, gif);
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                WebView2Api.SetWebResourceResponse(environment, args,
                    new MemoryStream(bytes, false), 200, "OK",
                    "Content-Type: " + (gif ? "image/gif" : "image/png") + "\r\n" +
                    "Access-Control-Allow-Origin: *\r\nCache-Control: no-store\r\n");
                return;
            }
            catch (Exception ex)
            {
                PluginLog.Debug("WebView2", "本地图片读取失败: " + ex.Message);
            }
        }

        // The host CEF handlers answer with a 200 text/html "File not found" page.
        WebView2Api.SetWebResourceResponse(environment, args,
            new MemoryStream(Encoding.UTF8.GetBytes("File not found"), false), 200, "OK",
            "Content-Type: text/html\r\nAccess-Control-Allow-Origin: *\r\n");
    }

    private static string ResolveFilePath(string uri, bool gif)
    {
        var candidates = new System.Collections.Generic.List<string>();
        if (gif)
        {
            var relative = uri.Replace("gif://", string.Empty);
            var resourceRoot = Path.Combine(Directory.GetCurrentDirectory(), "Resource");
            candidates.Add(Path.Combine(resourceRoot, relative));
            candidates.Add(Path.Combine(resourceRoot, relative.TrimStart('/', '\\')));
            candidates.Add(Path.Combine(resourceRoot, relative.Trim('/', '\\')));
        }
        else
        {
            var unescaped = Uri.UnescapeDataString(uri);
            var relative = unescaped.Replace("pngdown://", string.Empty);
            var downloadRoot = GetDownloadRoot();
            if (!string.IsNullOrEmpty(downloadRoot))
            {
                // Keep the host's exact Path.Combine(td.n, relative) first; the trimmed fallback
                // covers URL forms like pngdown:///CachePng/x where the leading slash would
                // otherwise make Path.Combine drop td.n.
                candidates.Add(Path.Combine(downloadRoot, relative));
                candidates.Add(Path.Combine(downloadRoot, relative.TrimStart('/', '\\')));
                candidates.Add(Path.Combine(downloadRoot, relative.Trim('/', '\\')));
            }
        }

        foreach (var candidate in candidates)
        {
            try
            {
                if (!string.IsNullOrEmpty(candidate) && File.Exists(candidate)) return candidate;
            }
            catch
            {
                // Try the next candidate.
            }
        }

        return candidates.Count > 0 ? candidates[0] : null;
    }

    private static string GetDownloadRoot()
    {
        try
        {
            return WPFLauncher.Util.td.n;
        }
        catch (Exception ex)
        {
            PluginLog.Debug("WebView2", "读取 pngdown 根目录失败: " + ex.Message);
            return null;
        }
    }

    private static byte[] GetEmbeddedChunkBytes()
    {
        lock (Gate)
        {
            if (_embeddedChunkBytes != null) return _embeddedChunkBytes;
            using (var stream = typeof(WebView2ResourceInterceptor).Assembly
                       .GetManifestResourceStream(EmbeddedChunkResource))
            {
                if (stream == null) return null;
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    _embeddedChunkBytes = buffer.ToArray();
                    return _embeddedChunkBytes;
                }
            }
        }
    }

    private static string SafeUrl(string url)
    {
        try
        {
            return new Uri(url).GetLeftPart(UriPartial.Path);
        }
        catch
        {
            return "<invalid-url>";
        }
    }
}
