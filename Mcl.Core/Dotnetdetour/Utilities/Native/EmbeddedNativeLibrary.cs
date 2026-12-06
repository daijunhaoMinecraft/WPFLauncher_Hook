using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Mcl.Core.Dotnetdetour.Utilities.Native;

/// <summary>
///     Loads native libraries that are embedded in Mcl.Core.dll into a per-user cache and then
///     calls <c>LoadLibrary</c> on the extracted file.
///     <para>
///         A later <c>[DllImport("name.dll")]</c> resolves to the already loaded module by base name,
///         so a plugin-only update (replacing Mcl.Core.dll) does not need extra files in the
///         launcher directory.
///     </para>
/// </summary>
internal static class EmbeddedNativeLibrary
{
    private const string ResourcePrefix = "Mcl.Core.Native.";

    private static readonly object Gate = new();
    private static readonly HashSet<string> Loaded = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Extracts and loads the embedded native library once per process.
    ///     Returns false with a diagnostic message instead of throwing when the library cannot be loaded.
    /// </summary>
    public static bool TryEnsureLoaded(string fileName, out string error)
    {
        if (string.IsNullOrEmpty(fileName)) throw new ArgumentException("Value cannot be empty.", nameof(fileName));

        error = null;
        lock (Gate)
        {
            if (Loaded.Contains(fileName)) return true;

            try
            {
                var path = ExtractToCache(fileName);
                var handle = LoadLibraryW(path);
                if (handle == IntPtr.Zero)
                {
                    var code = Marshal.GetLastWin32Error();
                    error = string.Format("{0} could not be loaded: Win32 {1} ({2})", fileName, code,
                        new Win32Exception(code).Message);
                    return false;
                }

                Loaded.Add(fileName);
                return true;
            }
            catch (Exception ex)
            {
                error = string.Format("{0} could not be extracted: {1}", fileName, ex.Message);
                return false;
            }
        }
    }

    private static string ExtractToCache(string fileName)
    {
        var bytes = ReadResource(ResourcePrefix + fileName);
        var directory = Path.Combine(GetCacheRoot(), ComputeSha256(bytes));
        var target = Path.Combine(directory, fileName);

        Directory.CreateDirectory(directory);
        if (File.Exists(target) && new FileInfo(target).Length == bytes.Length) return target;

        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            if (File.Exists(target)) File.Delete(target);
            File.Move(temporary, target);
        }
        finally
        {
            try
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            catch (IOException)
            {
                // A leftover temporary file is harmless; the extracted library below is authoritative.
            }
        }

        return target;
    }

    private static byte[] ReadResource(string resourceName)
    {
        using (var stream = typeof(EmbeddedNativeLibrary).Assembly.GetManifestResourceStream(resourceName))
        {
            if (stream == null)
                throw new InvalidOperationException("Embedded native resource '" + resourceName + "' is missing.");

            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
    }

    private static string GetCacheRoot()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
        return Path.Combine(root, "Mcl.Core", "native");
    }

    private static string ComputeSha256(byte[] bytes)
    {
        using (var sha256 = SHA256.Create())
        {
            var hash = sha256.ComputeHash(bytes);
            var builder = new StringBuilder(hash.Length * 2);
            foreach (var value in hash) builder.Append(value.ToString("x2"));
            return builder.ToString();
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibraryW(string fileName);
}
