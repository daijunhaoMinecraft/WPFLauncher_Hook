using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Mcl.Core.Tools;

public class X19Crypt
{
    private static readonly string[] _keys = new[]
    {
        "MK6mipwmOUedplb6", "OtEylfId6dyhrfdn", "VNbhn5mvUaQaeOo9", "bIEoQGQYjKd02U0J", "fuaJrPwaH2cfXXLP",
        "LEkdyiroouKQ4XN1", "jM1h27H4UROu427W", "DhReQada7gZybTDk", "ZGXfpSTYUvcdKqdY", "AZwKf7MWZrJpGR5W",
        "amuvbcHw38TcSyPU", "SI4QotspbjhyFdT0", "VP4dhjKnDGlSJtbB", "UXDZx4KhZywQ2tcn", "NIK73ZNvNqzva4kd",
        "WeiW7qU766Q1YQZI"
    };

    /// <summary>
    ///     Per-request material of the Bedrock mod (mczip) content key. The server folds it together
    ///     with the account id and the request device id, so the same device id must reach both calls.
    /// </summary>
    private const string ModKeySalt = "TG8hVJD3Lt1r86Cv";

    private const int ModContentHeaderLength = 64;

    private const int ModContentUuidOffset = 4;

    private const int ModContentUuidLength = 36;

    /// <summary>
    ///     First four bytes of an encrypted Bedrock mod content file. The host uses this marker to tell an
    ///     encrypted archive from a plain ZIP before it calls the unpacker.
    /// </summary>
    private static readonly byte[] ModContentHeaderMagic = { 0x90, 0x1D, 0x30, 0x01 };

    public static string Token { get; set; } = string.Empty;
    public static string UserId { get; set; } = string.Empty;

    public static string GetH5Token()
    {
        if (string.IsNullOrEmpty(Token))
            return string.Empty;
        return HashHelper.ComputeMD5(Encoding.UTF8.GetBytes(Token));
    }

    public static byte[] PickKey(byte query)
    {
        return Encoding.UTF8.GetBytes(_keys[(query >> 4) & 15]);
    }

    public static string DecryptX19Body(byte[] body)
    {
        if (body == null) throw new ArgumentNullException(nameof(body));
        const int ivLength = 16;
        var encryptedLength = body.Length - ivLength - 1;
        if (encryptedLength < 16 || encryptedLength % 16 != 0)
            throw new ArgumentException("The X19 body must contain an IV, complete AES blocks and a selector.",
                nameof(body));
        var iv = new byte[ivLength];
        var encrypted = new byte[encryptedLength];
        Buffer.BlockCopy(body, 0, iv, 0, iv.Length);
        Buffer.BlockCopy(body, iv.Length, encrypted, 0, encrypted.Length);
        var plaintext = AesHelper.AesCbcDecrypt(PickKey(body[body.Length - 1]), encrypted, iv);
        var last = plaintext.Length - 1;
        var trailerCharacters = 0;
        while (last >= 0 && trailerCharacters < 16)
        {
            if (plaintext[last] != 0) trailerCharacters++;
            last--;
        }

        if (trailerCharacters != 16) throw new FormatException("The X19 body has an invalid random trailer.");
        return Encoding.UTF8.GetString(plaintext, 0, last + 1);
    }

    public static byte[] HttpEncrypt(byte[] bodyIn)
    {
        byte[] array4;
        try
        {
            var array = new byte[(int)Math.Ceiling((bodyIn.Length + 16) / 16.0) * 16];
            Array.Copy(bodyIn, array, bodyIn.Length);
            var bytes = Encoding.ASCII.GetBytes(StringExtensions.RandStringRunes(16));
            for (var i = 0; i < bytes.Length; i++) array[i + bodyIn.Length] = bytes[i];
            var b = (byte)((new Random().Next(0, 15) << 4) | 2);
            var bytes2 = Encoding.ASCII.GetBytes(StringExtensions.RandStringRunes(16));
            var array2 = AesHelper.AesCbcEncrypt(PickKey(b), array, bytes2);
            var array3 = new byte[16 + array2.Length + 1];
            Array.Copy(bytes2, 0, array3, 0, 16);
            Array.Copy(array2, 0, array3, 16, array2.Length);
            array3[array3.Length - 1] = b;
            array4 = array3;
        }
        catch
        {
            array4 = new byte[0];
        }

        return array4;
    }

    public static string ComputeDynamicToken(string path, string body) =>
        ComputeDynamicTokenCore(path, body, HashHelper.ComputeMD5(Encoding.UTF8.GetBytes(Token)));

    public static string ComputeDynamicToken(string path, string body, byte[] token) =>
        ComputeDynamicTokenCore(path, body, token.ToHex());

    private static string ComputeDynamicTokenCore(string path, string body, string tokenHash)
    {
        if (path == null) throw new ArgumentNullException(nameof(path));
        var hash = HashHelper.ComputeMD5(Encoding.UTF8.GetBytes(tokenHash + body + "0eGsBkhl" + path.TrimEnd('?')));
        var bytes = Encoding.ASCII.GetBytes(hash);
        var transformed = new byte[bytes.Length];
        // Rotate the complete ASCII bit stream left by six bits, then XOR with the original.
        for (var index = 0; index < bytes.Length; index++)
            transformed[index] =
                (byte)(((bytes[index] << 6) | (bytes[(index + 1) % bytes.Length] >> 2)) ^ bytes[index]);
        return Convert.ToBase64String(transformed).Substring(0, 16).Replace("+", "m").Replace("/", "o") + "1";
    }

    /// <summary>
    ///     Derives the AES key of one Bedrock mod item from the JWT <c>contentKey</c> that the item key
    ///     list returns. The server XORs the base64 key with the per-request material, folded over the
    ///     first sixteen bytes and applied from the last byte backwards.
    /// </summary>
    public static string CreateModContentKey(string deviceId, string contentKey, string userId)
    {
        if (string.IsNullOrEmpty(deviceId)) throw new ArgumentNullException(nameof(deviceId));
        if (string.IsNullOrEmpty(contentKey)) throw new ArgumentNullException(nameof(contentKey));

        var key = Convert.FromBase64String(contentKey);
        if (key.Length < 16)
            throw new FormatException("The mod content key must decode to at least 16 bytes.");

        var material = Encoding.UTF8.GetBytes(ModKeySalt + (userId ?? string.Empty) + deviceId);
        for (var index = material.Length - 1; index >= 0; index--) key[index % 16] ^= material[index];
        return Encoding.ASCII.GetString(key);
    }

    /// <summary>
    ///     True when the buffer carries the encrypted mod content header. The host checks the same marker to
    ///     route a file to the decrypting unpacker instead of the plain ZIP extractor.
    /// </summary>
    public static bool IsModContent(byte[] data)
    {
        if (data == null || data.Length <= ModContentHeaderLength) return false;
        for (var index = 0; index < ModContentHeaderMagic.Length; index++)
            if (data[index] != ModContentHeaderMagic[index])
                return false;
        return true;
    }

    /// <summary>
    ///     Decrypts one <c>.mczip</c> payload. Returns <c>null</c> when the archive header carries another
    ///     content uuid, which is how an unencrypted archive is recognised.
    /// </summary>
    public static byte[] DecryptModContent(byte[] data, byte[] key, string contentUuid)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (string.IsNullOrEmpty(contentUuid) || contentUuid.Length != ModContentUuidLength) return null;
        if (data.Length <= ModContentHeaderLength) return null;

        var header = Encoding.ASCII.GetString(data, ModContentUuidOffset, ModContentUuidLength);
        if (!string.Equals(header, contentUuid, StringComparison.Ordinal)) return null;

        var payloadLength = data.Length - ModContentHeaderLength;
        // .NET AES-CFB decryption expects whole blocks; the tail is truncated to the original length.
        var padded = new byte[Math.Max(16, (payloadLength + 15) / 16 * 16)];
        Buffer.BlockCopy(data, ModContentHeaderLength, padded, 0, payloadLength);

        var decrypted = AesHelper.AesCfbDecrypt(key, padded, key);
        if (decrypted == null) return null;

        var payload = new byte[payloadLength];
        Buffer.BlockCopy(decrypted, 0, payload, 0, payloadLength);
        return payload;
    }

    /// <summary>
    ///     Wraps one unpacked file into the same container that <see cref="DecryptModContent" /> reads, so the
    ///     extracted resources stay encrypted at rest instead of being stored as plain files.
    /// </summary>
    public static byte[] EncryptModContent(byte[] content, byte[] key, string contentUuid)
    {
        if (content == null) throw new ArgumentNullException(nameof(content));
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (string.IsNullOrEmpty(contentUuid) || contentUuid.Length != ModContentUuidLength) return null;

        // CFB keeps the plaintext length, so the tail of the encrypted whole blocks is dropped again.
        var padded = new byte[Math.Max(16, (content.Length + 15) / 16 * 16)];
        Buffer.BlockCopy(content, 0, padded, 0, content.Length);

        var encrypted = AesHelper.AesCfbEncrypt(key, padded, key);
        if (encrypted == null) return null;

        var container = new byte[ModContentHeaderLength + content.Length];
        Buffer.BlockCopy(ModContentHeaderMagic, 0, container, 0, ModContentHeaderMagic.Length);
        var uuid = Encoding.ASCII.GetBytes(contentUuid);
        Buffer.BlockCopy(uuid, 0, container, ModContentUuidOffset, ModContentUuidLength);
        Buffer.BlockCopy(encrypted, 0, container, ModContentHeaderLength, content.Length);
        return container;
    }
}