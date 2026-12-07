using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Mcl.Core.Tools;

namespace NeteaseNetGamePlay.Tools;

/// <summary>
/// 网易网络游戏通信与底层加密工具类
/// </summary>
public static class NeteaseCryptoHelper
{
    // 网易 Token 加解密专属固定密钥和 IV
    private static readonly byte[] DefaultTokenKey = Encoding.ASCII.GetBytes("debbde3548928fab");
    private static readonly byte[] DefaultTokenIv = Encoding.ASCII.GetBytes("afd4c5c5a7c456a1");

    #region ================== Token 业务逻辑 ==================

    public static string EncryptToken(string token)
    {
        string prefix = GetRandomString(8);
        string suffix = GetRandomString(8);
        string rawString = prefix + token + suffix;
        
        byte[] encryptedBytes = AesCbcEncrypt(
            Encoding.ASCII.GetBytes(rawString), 
            DefaultTokenKey, 
            DefaultTokenIv, 
            PaddingMode.Zeros);
            
        return BytesToHex(encryptedBytes);
    }

    public static string DecryptToken(string encryptedHexToken)
    {
        byte[] decryptedBytes = AesCbcDecrypt(
            HexToBytes(encryptedHexToken), 
            DefaultTokenKey, 
            DefaultTokenIv, 
            PaddingMode.Zeros);
            
        // 跳过前8位随机字符，截取中间的16位Token
        return Encoding.ASCII.GetString(decryptedBytes.Skip(8).Take(16).ToArray());
    }

    #endregion

    #region ================== 基础工具方法 ==================

    /// <summary>
    /// 获取安全的随机字符串
    /// </summary>
    public static string GetRandomString(int length, bool useNum = true, bool useLow = true, bool useUpp = true, string custom = "")
    {
        string charPool = custom;
        if (useNum) charPool += "0123456789";
        if (useLow) charPool += "abcdefghijklmnopqrstuvwxyz";
        if (useUpp) charPool += "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        if (string.IsNullOrEmpty(charPool))
            throw new ArgumentException("字符池不能为空");
        if (length < 0)
            throw new ArgumentOutOfRangeException(nameof(length));

        // 使用 .NET 现代的安全随机数生成器
        StringBuilder result = new(length);
        for (int i = 0; i < length; i++)
        {
            int index = NextInt32(charPool.Length);
            result.Append(charPool[index]);
        }
        return result.ToString();
    }

    /// <summary>
    /// 生成 [0, maxExclusive) 内的加密安全随机整数。net48 没有 RandomNumberGenerator.GetInt32，
    /// 这里用拒绝采样去掉取模偏差。
    /// </summary>
    private static int NextInt32(int maxExclusive)
    {
        if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));

        uint bound = (uint)maxExclusive;
        uint limit = uint.MaxValue - uint.MaxValue % bound;
        byte[] buffer = new byte[4];
        using RandomNumberGenerator rng = RandomNumberGenerator.Create();
        while (true)
        {
            rng.GetBytes(buffer);
            uint value = BitConverter.ToUInt32(buffer, 0);
            if (value < limit) return (int)(value % bound);
        }
    }

    /// <summary>
    /// 高效的 Byte 数组转 Hex 字符串 (大写)
    /// </summary>
    public static string BytesToHex(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0) return string.Empty;
        // net48 没有 Convert.ToHexString，复用 Tools 中已有的十六进制编码
        return bytes.ToHex(true);
    }

    /// <summary>
    /// 高效的 Hex 字符串转 Byte 数组
    /// </summary>
    public static byte[] HexToBytes(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return Array.Empty<byte>();
        // net48 没有 Convert.FromHexString
        if (hex.Length % 2 != 0) throw new FormatException("十六进制字符串长度必须为偶数");

        byte[] result = new byte[hex.Length / 2];
        for (int i = 0; i < result.Length; i++)
        {
            int high = HexValue(hex[i * 2]);
            int low = HexValue(hex[i * 2 + 1]);
            if (high < 0 || low < 0)
                throw new FormatException($"非法的十六进制字符: '{hex[i * 2]}{hex[i * 2 + 1]}'");
            result[i] = (byte)((high << 4) | low);
        }
        return result;
    }

    private static int HexValue(char value)
    {
        if (value >= '0' && value <= '9') return value - '0';
        if (value >= 'a' && value <= 'f') return value - 'a' + 10;
        if (value >= 'A' && value <= 'F') return value - 'A' + 10;
        return -1;
    }

    /// <summary>
    /// 随机生成指定长度的 IV 向量
    /// </summary>
    public static byte[] GenerateRandomIv(int length)
    {
        const string charPool = "abcdefghijklmnprstuvwzyx0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));

        StringBuilder sb = new(length);
        for (int i = 0; i < length; i++)
        {
            sb.Append(charPool[NextInt32(charPool.Length)]);
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public static byte[] GetDefaultIv() => Encoding.UTF8.GetBytes("1234567890123456");

    #endregion

    #region ================== AES 加解密核心实现 ==================

    /// <summary>
    /// 通用 AES CBC 加密
    /// </summary>
    public static byte[] AesCbcEncrypt(byte[] data, byte[] key, byte[] iv, PaddingMode padding = PaddingMode.PKCS7)
    {
        using Aes aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = padding;
        aes.Key = key;
        aes.IV = iv;
        
        using ICryptoTransform encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(data, 0, data.Length);
    }

    /// <summary>
    /// 通用 AES CBC 解密
    /// </summary>
    public static byte[] AesCbcDecrypt(byte[] data, byte[] key, byte[] iv, PaddingMode padding = PaddingMode.PKCS7)
    {
        using Aes aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = padding;
        aes.Key = key;
        aes.IV = iv;
        
        using ICryptoTransform decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(data, 0, data.Length);
    }

    /// <summary>
    /// 通用 AES ECB 加密
    /// </summary>
    public static byte[] AesEcbEncrypt(byte[] data, byte[] key, PaddingMode padding = PaddingMode.PKCS7)
    {
        key = NormalizeKeySize(key);
        using Aes aes = Aes.Create();
        aes.Mode = CipherMode.ECB;
        aes.Padding = padding;
        aes.Key = key;
        
        using ICryptoTransform encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(data, 0, data.Length);
    }

    /// <summary>
    /// 通用 AES ECB 解密
    /// </summary>
    public static byte[] AesEcbDecrypt(byte[] data, byte[] key, PaddingMode padding = PaddingMode.PKCS7)
    {
        key = NormalizeKeySize(key);
        using Aes aes = Aes.Create();
        aes.Mode = CipherMode.ECB;
        aes.Padding = padding;
        aes.Key = key;
        
        using ICryptoTransform decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(data, 0, data.Length);
    }

    /// <summary>
    /// 特殊 AES CFB 解密 (带前置 Zero Padding 读取)
    /// </summary>
    public static byte[]? AesCfbDecrypt(byte[] data, byte[] key, byte[] iv)
    {
        try
        {
            using Aes aes = Aes.Create();
            aes.Mode = CipherMode.CFB;
            aes.Padding = PaddingMode.Zeros;
            aes.Key = key;
            aes.IV = iv;

            using MemoryStream memoryStream = new(data);
            using CryptoStream cryptoStream = new(memoryStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
            
            byte[] buffer = new byte[data.Length + 32];
            int bytesRead = cryptoStream.Read(buffer, 0, buffer.Length);
            
            byte[] result = new byte[bytesRead];
            Array.Copy(buffer, 0, result, 0, bytesRead);
            return result;
        }
        catch (Exception)
        {
            // 解密失败由调用方根据 null 判断，Tools 层不直接写控制台
            return null;
        }
    }

    /// <summary>
    /// 特殊的自定义长度补充 CBC 加密 (对应原 AES_CBC256_Encrypt)
    /// </summary>
    public static byte[] AesCbcCustomPaddingEncrypt(byte[] key, byte[] data, byte[] iv)
    {
        int remainder = 16 - (data.Length % 16);
        if (remainder == 16) remainder = 0;

        int blockCount = (data.Length >= 16) 
            ? (data.Length / 16) + (remainder != 0 ? 1 : 0) 
            : 1;

        byte[] paddedData = new byte[blockCount * 16];
        Array.Copy(data, paddedData, data.Length);
        
        for (int i = 0; i < remainder; i++)
        {
            paddedData[data.Length + i] = (byte)remainder;
        }

        return AesCbcEncrypt(paddedData, key, iv, PaddingMode.None);
    }

    /// <summary>
    /// 规整密钥长度为合法的 AES 密钥大小 (16, 24, 或 32 bytes)
    /// </summary>
    private static byte[] NormalizeKeySize(byte[] key)
    {
        if (key.Length == 16 || key.Length == 24 || key.Length == 32) return key;

        int targetLength = key.Length < 16 ? 16 : (key.Length < 24 ? 24 : 32);
        byte[] newKey = new byte[targetLength];
        Array.Copy(key, newKey, Math.Min(key.Length, targetLength));
        return newKey;
    }

    #endregion
}