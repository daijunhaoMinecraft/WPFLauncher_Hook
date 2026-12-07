using System;
using System.Text;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Tools;
using NeteaseNetGamePlay.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
namespace Mcl.Core.Dotnetdetour.Features.Authentication.Core;

public class RebuildX19Crypto : IMethodHook
{
    // 重构 X19 相关算法
    public const string ClassName = "WPFLauncher.Util.su";
    
    [HookMethod(ClassName, "b")]
    public static byte[] HttpEncrypt(string path, string body, out string key)
    {
        // HttpEncrypt(path, body, out key);
        var result = X19Crypt.HttpEncrypt(Encoding.UTF8.GetBytes(body));
        var x19Key = X19Crypt.PickKey(result[result.Length - 1]);
        key = Encoding.UTF8.GetString(x19Key);
        if (WpfConfig.EnableVerboseLogging && WpfConfig.LogSensitiveAccountDetails)
            PluginLog.Debug("Auth", 
                $"HttpEncrypt: Path: {path} Body: {body}, EncryptBytesCount: {result.Length}, EncryptKey: {key}");
        return result;
    }

    [HookMethod(ClassName, "c")]
    public static string HttpDecrypt(byte[] encryptBody, out string key)
    {
        var result = X19Crypt.DecryptX19Body(encryptBody);
        var x19Key = X19Crypt.PickKey(encryptBody[encryptBody.Length - 1]);
        key = Encoding.UTF8.GetString(x19Key);
        if (WpfConfig.EnableVerboseLogging && WpfConfig.LogSensitiveAccountDetails)
            PluginLog.Debug("Auth", 
                $"HttpDecrypt: EncryptBodyCount: {encryptBody.Length}, DecryptBody: {result}, EncryptKey: {key}");
        return result;
    }

    [OriginalMethod]
    public static string ParseResponseLogin(byte[] encryptBody, out string key)
    {
        key = "";
        return "";
    }


    [HookMethod(ClassName, "d", "ParseResponseLogin")]
    public static string ParseResponseLoginHook(byte[] encryptBody, out string key)
    {
        // var result = ParseResponseLogin(encryptBody, out key);
        var decrypted = HttpDecrypt(encryptBody, out key);
        var result = ProtectEntityToken(decrypted);
        if (WpfConfig.EnableVerboseLogging && WpfConfig.LogSensitiveAccountDetails)
            PluginLog.Debug("Auth", 
                $"ParseResponseLogin: EncryptBodyCount: {encryptBody.Length}, DecryptBody: {result}, EncryptKey: {key}");
        return result;
    }

    /// <summary>
    ///     Replaces <c>entity.token</c> with the launcher's protected token form before the login JSON
    ///     leaves this hook. Everything that reads the response afterwards therefore only sees the
    ///     protected value: a random prefix and suffix around the token, AES-CBC encrypted and hex encoded.
    /// </summary>
    private static string ProtectEntityToken(string json)
    {
        if (string.IsNullOrEmpty(json)) return json;

        JObject document;
        try
        {
            document = JObject.Parse(json);
        }
        catch (JsonException)
        {
            PluginLog.Debug("Auth", "ParseResponseLogin: the decrypted body is not a JSON object, the token stays as it is.");
            return json;
        }

        var entity = document["entity"] as JObject;
        var token = entity?["token"];
        if (token == null || token.Type != JTokenType.String)
        {
            PluginLog.Debug("Auth", "ParseResponseLogin: the login response carries no entity token.");
            return json;
        }

        var plainToken = token.Value<string>();
        if (string.IsNullOrEmpty(plainToken))
        {
            PluginLog.Debug("Auth", "ParseResponseLogin: the login response carries an empty entity token.");
            return json;
        }

        string protectedToken;
        try
        {
            protectedToken = NeteaseCryptoHelper.EncryptToken(plainToken);
        }
        catch (Exception exception)
        {
            // Keep the login flow alive: the host accepts the plain token as before, only protection is lost.
            PluginLog.Error("Auth", exception,
                "ParseResponseLogin: protecting the entity token failed, the plain token is returned.");
            return json;
        }

        entity["token"] = protectedToken;
        PluginLog.Debug("Auth", $"ParseResponseLogin: entity token protected ({plainToken.Length} chars).");
        return document.ToString(Formatting.None);
    }

    [HookMethod(ClassName, "e")]
    public static string ComputeDynamicToken(string path, string body)
    {
        var result = X19Crypt.ComputeDynamicToken(path, body);
        if (WpfConfig.EnableVerboseLogging && WpfConfig.LogSensitiveAccountDetails)
            PluginLog.Debug("Auth", 
                $"DynamicToken: Body: {body}, Path: {path}, UserToken: {result}, UserId: {X19Crypt.UserId}");
    
        return result;
    }

    [HookMethod(ClassName, "f")]
    public static string GetH5Token()
    {
        var result = X19Crypt.GetH5Token();
        if (WpfConfig.EnableVerboseLogging && WpfConfig.LogSensitiveAccountDetails) PluginLog.Debug("Auth", $"GetH5Token: Token: {X19Crypt.Token}, H5Token: {result}");

        return result;
    }

    [OriginalMethod]
    public static void GetItemInfoOriginal(string itemId, bool unk)
    {
    }

    [HookMethod(ClassName, "k", nameof(GetItemInfoOriginal))]
    public static void GetItemInfoHook(string itemId, bool unk)
    {
        PluginLog.Info("Unzip", $"GetItemInfo, itemId: {itemId}, unkBool: {unk}");
        if (ModUnpackService.EnsureItemKey(itemId)) return;

        // The native resolver stays reachable: it can still own items this plugin cannot resolve,
        // and UnzipModJson only falls back to it for those items.
        ModUnpackService.MarkNativeFallback(itemId);
        PluginLog.Debug("Unzip", $"GetItemInfo: falling back to the native resolver, item={itemId}");
        try
        {
            GetItemInfoOriginal(itemId, unk);
        }
        catch (Exception ex)
        {
            PluginLog.Warn("Unzip", $"GetItemInfo native fallback failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    [OriginalMethod]
    public static int UnzipModJsonOriginal(string path) => 0;

    [HookMethod(ClassName, "l", nameof(UnzipModJsonOriginal))]
    public static int UnzipModJson(string path)
    {
        PluginLog.Info("Unzip", $"UnzipMod: {path}");

        try
        {
            if (ModUnpackService.TryUnpack(path)) return 0;
        }
        catch (Exception ex)
        {
            PluginLog.Warn("Unzip", $"UnzipMod failed: {ex.GetType().Name}: {ex.Message}, path={path}");
        }

        // Never hand the archive back when the native resolver never saw this item: it has no key.
        if (!ModUnpackService.CanFallBackToNative(path)) return 1;

        PluginLog.Debug("Unzip", $"UnzipMod: falling back to the native unpacker, path={path}");
        try
        {
            return UnzipModJsonOriginal(path);
        }
        catch (Exception ex)
        {
            PluginLog.Error("Unzip",
                $"UnzipMod native fallback failed: {ex.GetType().Name}: {ex.Message}, path={path}");
            return 1;
        }
    }
}