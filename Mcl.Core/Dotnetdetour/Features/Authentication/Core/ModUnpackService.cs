using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using Mcl.Core.NeteaseProtocol;
using Mcl.Core.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mcl.Core.Dotnetdetour.Features.Authentication.Core;

/// <summary>
///     Resolves Bedrock mod item keys and unpacks the <c>.mczip</c> archives of an installed mod.
/// </summary>
/// <remarks>
///     The host delegates both steps to its native core: GetItemInfo remembers the key of one item and
///     UnzipModJson decrypts every archive with the remembered key. This plugin replaces both calls, so
///     the key list protocol and the archive layout are implemented here: request one key per item id,
///     read the JWT content key, derive the AES-CFB key with the request device id, decrypt the payload
///     and extract the ZIP inside it. Extracted files are written back into the same encrypted container
///     the host expects to find in a pack directory, not as plain files and not as a new ZIP. Calls never
///     throw to the host; failures fall back to the native unpacker, therefore the state is kept per item id.
/// </remarks>
internal static class ModUnpackService
{
    private const string Module = "Unzip";

    private const string ItemKeyListPath = "/pe-item/get-encryption-key-list-for-guests";

    private const string ItemKeyServerName = "CoreServerUrl";

    private const string ItemKeyServerFallbackName = "ApiGatewayUrl";

    // The host resolves the item key right before unpacking, so a stalled request freezes that flow.
    private const int KeyRequestTimeoutMilliseconds = 8000;

    private static readonly object Sync = new object();

    private static readonly Dictionary<string, ModContentKey> ItemKeys =
        new(StringComparer.Ordinal);

    private static readonly HashSet<string> NativeFallbackItems = new(StringComparer.Ordinal);

    private static ModContentKey lastKey;

    private static string lastNativeFallbackItem;

    /// <summary>Fetches the decryption key of one item and remembers it for the following archives.</summary>
    public static bool EnsureItemKey(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;

        lock (Sync)
        {
            if (ItemKeys.TryGetValue(itemId, out var cached))
            {
                lastKey = cached;
                return true;
            }
        }

        var fetched = FetchItemKey(itemId);
        if (fetched == null) return false;

        lock (Sync)
        {
            ItemKeys[itemId] = fetched;
            lastKey = fetched;
        }

        PluginLog.Debug(Module, $"GetItemInfo resolved: item={itemId}, contentUuid={fetched.ContentUuid}");
        return true;
    }

    /// <summary>Remembers that the native resolver handled this item, so archives may use it too.</summary>
    public static void MarkNativeFallback(string itemId)
    {
        lock (Sync)
        {
            NativeFallbackItems.Add(itemId ?? string.Empty);
            lastNativeFallbackItem = itemId;
        }
    }

    /// <summary>
    ///     Decrypts one archive and writes every entry back into the encrypted container the host keeps in a
    ///     pack directory. Returns <c>true</c> when the file is consumed (the host deletes it afterwards), or
    ///     <c>false</c> when only the native unpacker can handle it.
    /// </summary>
    public static bool TryUnpack(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        // A previous run already unpacked this archive: nothing left to report to the host.
        if (!File.Exists(path)) return true;

        var destination = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(destination)) return false;

        byte[] data;
        try
        {
            data = File.ReadAllBytes(path);
        }
        catch (Exception ex)
        {
            PluginLog.Warn(Module, $"UnzipMod: reading {path} failed: {ex.GetType().Name}: {ex.Message}");
            return false;
        }

        if (!X19Crypt.IsModContent(data))
        {
            // The host only routes encrypted containers here, so a plain ZIP keeps its plain layout.
            PluginLog.Debug(Module, () => $"UnzipMod: {path} is not an encrypted container, extracting as a plain ZIP");
            return TryExtractArchive(data, destination, path, null);
        }

        if (!TryDecryptArchive(data, out var payload, out var itemKey))
        {
            PluginLog.Warn(Module, $"UnzipMod: no cached item key decrypts {path}");
            return false;
        }

        return TryExtractArchive(payload, destination, path, itemKey);
    }

    /// <summary>
    ///     True when the host's native unpacker saw a GetItemInfo for the item owning this archive,
    ///     which is the only case where it can have a key this plugin does not.
    /// </summary>
    public static bool CanFallBackToNative(string path)
    {
        lock (Sync)
        {
            if (NativeFallbackItems.Count == 0) return false;
            var itemId = FindItemId(path);
            if (itemId == null) return lastNativeFallbackItem != null;
            return NativeFallbackItems.Contains(itemId);
        }
    }

    /// <summary>
    ///     Decrypts the archive with the item key whose content uuid matches the header. The host resolves
    ///     the key immediately before unpacking, so the most recent one is tried first.
    /// </summary>
    private static bool TryDecryptArchive(byte[] data, out byte[] payload, out ModContentKey itemKey)
    {
        payload = null;
        itemKey = null;

        var candidates = new List<ModContentKey>();
        lock (Sync)
        {
            if (lastKey != null) candidates.Add(lastKey);
            foreach (var cached in ItemKeys.Values)
                if (!ReferenceEquals(cached, lastKey))
                    candidates.Add(cached);
        }

        foreach (var candidate in candidates)
        {
            var decrypted = X19Crypt.DecryptModContent(data, candidate.Key, candidate.ContentUuid);
            if (decrypted == null) continue;

            payload = decrypted;
            itemKey = candidate;
            lock (Sync)
            {
                lastKey = candidate;
            }

            PluginLog.Debug(Module,
                () => $"UnzipMod: decrypted with item={candidate.ItemId}, contentUuid={candidate.ContentUuid}, payloadBytes={decrypted.Length}");
            return true;
        }

        return false;
    }

    /// <summary>Finds the cached item id that owns the archive through the temp directory layout.</summary>
    private static string FindItemId(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        foreach (var itemId in ItemKeys.Keys)
            if (IsItemDirectory(path, itemId))
                return itemId;
        foreach (var itemId in NativeFallbackItems)
            if (IsItemDirectory(path, itemId))
                return itemId;
        return null;
    }

    private static bool IsItemDirectory(string path, string itemId) =>
        !string.IsNullOrEmpty(itemId) &&
        path.IndexOf("\\" + itemId + "\\", StringComparison.OrdinalIgnoreCase) >= 0;

    private static ModContentKey FetchItemKey(string itemId)
    {
        var userId = X19Crypt.UserId;
        if (string.IsNullOrEmpty(X19Crypt.Token) || string.IsNullOrEmpty(userId))
        {
            PluginLog.Debug(Module, "GetItemInfo skipped: no authenticated session");
            return null;
        }

        var baseUrl = ResolveServerUrl();
        if (string.IsNullOrEmpty(baseUrl))
        {
            PluginLog.Warn(Module, "GetItemInfo skipped: the server list has no core server url");
            return null;
        }

        // The account key returned by the server is folded with this device id, so both requests
        // must use the same generated value.
        var deviceId = Guid.NewGuid().ToString("N");
        var body = JsonConvert.SerializeObject(new { device_id = deviceId, item_ids = new[] { itemId } });

        string response;
        try
        {
            response = X19Http.Post(ItemKeyListPath, body, baseUrl, X19Http.RequestType.Encrypt,
                KeyRequestTimeoutMilliseconds);
        }
        catch (Exception ex)
        {
            var reason = ex.GetBaseException();
            PluginLog.Warn(Module,
                $"GetItemInfo request failed: {reason.GetType().Name}: {reason.Message}, item={itemId}");
            return null;
        }

        if (string.IsNullOrEmpty(response))
        {
            PluginLog.Warn(Module, $"GetItemInfo returned an empty response, item={itemId}");
            return null;
        }

        try
        {
            return ParseKeyResponse(response, itemId, deviceId, userId);
        }
        catch (Exception ex)
        {
            PluginLog.Warn(Module,
                $"GetItemInfo response is not usable: {ex.GetType().Name}: {ex.Message}, item={itemId}");
            return null;
        }
    }

    private static string ResolveServerUrl()
    {
        var url = WpfConfig.ServerList?[ItemKeyServerName]?.ToString();
        if (string.IsNullOrEmpty(url)) url = WpfConfig.ServerList?[ItemKeyServerFallbackName]?.ToString();
        return url;
    }

    private static ModContentKey ParseKeyResponse(string response, string itemId, string deviceId, string userId)
    {
        var json = JObject.Parse(response);
        if (!string.Equals(json["code"]?.ToString(), "0", StringComparison.Ordinal))
        {
            PluginLog.Warn(Module,
                $"GetItemInfo rejected: code={json["code"]}, message={json["message"]}, item={itemId}");
            return null;
        }

        if (json["entities"] is not JArray entities) return null;

        foreach (var entity in entities)
        {
            var entityItemId = entity["item_id"]?.ToString();
            if (!string.IsNullOrEmpty(entityItemId) && !string.Equals(entityItemId, itemId, StringComparison.Ordinal))
                continue;

            var key = TryCreateContentKey(entity["jwt"]?.ToString(), deviceId, userId, itemId);
            if (key != null) return key;
        }

        PluginLog.Warn(Module, $"GetItemInfo returned no usable key, item={itemId}");
        return null;
    }

    private static ModContentKey TryCreateContentKey(string jwt, string deviceId, string userId, string itemId)
    {
        if (string.IsNullOrEmpty(jwt)) return null;

        var segments = jwt.Split('.');
        if (segments.Length != 3) return null;

        var payload = segments[1].Replace('-', '+').Replace('_', '/');
        switch (payload.Length % 4)
        {
            case 2:
                payload += "==";
                break;
            case 3:
                payload += "=";
                break;
        }

        var content = JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
        var contentUuid = content["contentUuid"]?.ToString();
        var contentKey = content["contentKey"]?.ToString();
        if (string.IsNullOrEmpty(contentUuid) || string.IsNullOrEmpty(contentKey)) return null;

        var keyText = X19Crypt.CreateModContentKey(deviceId, contentKey, userId);
        return new ModContentKey
        {
            ItemId = itemId,
            ContentUuid = contentUuid,
            Key = Encoding.ASCII.GetBytes(keyText)
        };
    }

    private static bool TryExtractArchive(byte[] payload, string destination, string source, ModContentKey itemKey)
    {
        try
        {
            var root = Path.GetFullPath(destination);
            if (!root.EndsWith("\\", StringComparison.Ordinal)) root += "\\";

            var extracted = 0;
            using (var stream = new MemoryStream(payload, false))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    // Directory entries have no file name.
                    if (string.IsNullOrEmpty(entry.Name)) continue;

                    var target = Path.GetFullPath(Path.Combine(root, entry.FullName.Replace('/', '\\')));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        PluginLog.Warn(Module,
                            $"UnzipMod: skipped archive entry outside the target directory: {entry.FullName}");
                        continue;
                    }

                    var content = ReadEntry(entry);
                    if (itemKey != null)
                    {
                        // The host keeps every resource of a pack in the container that carried it, so the
                        // extracted file is encrypted again instead of being stored as a readable file.
                        content = X19Crypt.EncryptModContent(content, itemKey.Key, itemKey.ContentUuid);
                        if (content == null)
                        {
                            PluginLog.Warn(Module,
                                $"UnzipMod: encrypting {entry.FullName} with item={itemKey.ItemId} failed");
                            return false;
                        }
                    }

                    var directory = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                    File.WriteAllBytes(target, content);
                    extracted++;
                }
            }

            if (extracted == 0)
            {
                PluginLog.Warn(Module, $"UnzipMod: {source} contains no file");
                return false;
            }

            PluginLog.Debug(Module,
                () => $"UnzipMod: extracted {extracted} files, reEncrypted={itemKey != null}");
            return true;
        }
        catch (Exception ex)
        {
            PluginLog.Warn(Module,
                $"UnzipMod: {source} is not a readable archive: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry)
    {
        using (var stream = entry.Open())
        using (var buffer = new MemoryStream(entry.Length >= 0 && entry.Length < int.MaxValue ? (int)entry.Length : 0))
        {
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }

    private sealed class ModContentKey
    {
        public string ItemId;
        public string ContentUuid;
        public byte[] Key;
    }
}
