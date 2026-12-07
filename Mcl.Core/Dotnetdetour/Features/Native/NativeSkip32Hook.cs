using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using Mcl.Core.Tools;
using Net.Nekocurit.Cipher;

namespace Mcl.Core.Dotnetdetour.Features.Native;

/// <summary>
///     Replaces the host's native token cipher helpers (<c>WPFLauncher.Util.st</c>) with managed code.
/// </summary>
/// <remarks>
///     The host keeps a ten-byte Skip32 key in that object and uses it for the account uid and the role
///     uuid, and it validates the local multiplayer token with an AES-128-ECB block: the second half of
///     the 32-byte token is the encrypted first half, keyed with the game process id. Both algorithms
///     already exist in the tools layer (<see cref="Skip32Cipher" />, <see cref="AesHelper" />), so the
///     hooks only forward to them. A key the constructor did not see keeps the native implementation.
/// </remarks>
internal sealed class NativeSkip32Hook : IMethodHook
{
    private const string TargetType = "WPFLauncher.Util.st";

    private const string Module = "LanCrypto";

    private const int TokenHalfLength = 16;

    private static readonly ConditionalWeakTable<object, Skip32Cipher> Ciphers =
        new ConditionalWeakTable<object, Skip32Cipher>();

    private static int _warnedInvalidKey;

    private static int _warnedMissingCipher;

    private static int _announcedManagedCipher;

    private static int _cipherCalls;

    private static int _tokenChecks;

    private static int _tokenFailures;

    [OriginalMethod]
    private static void CreateCipherOriginal(object instance, byte[] key)
    {
    }

    [HookMethod(TargetType, ".ctor", nameof(CreateCipherOriginal))]
    private static void CreateCipher(object instance, byte[] key)
    {
        if (instance == null) return;
        if (key == null || key.Length != Skip32Cipher.KeySize)
        {
            if (Interlocked.Exchange(ref _warnedInvalidKey, 1) == 0)
                PluginLog.Warn(Module,
                    $"Token cipher received {key?.Length ?? 0} key bytes, Skip32 needs {Skip32Cipher.KeySize}; using the native implementation.");
            CreateCipherOriginal(instance, key);
            return;
        }

        Ciphers.Remove(instance);
        Ciphers.Add(instance, new Skip32Cipher(key));

        AnnounceManagedCipher(key.Length);
        PluginLog.Debug(Module, () => $"Skip32 cipher created: keyLength={key.Length}");

        // The original constructor only copies the key into the host field, so keeping it running costs
        // nothing and leaves the relocated implementation usable if this instance ever misses the table.
        try
        {
            CreateCipherOriginal(instance, key);
        }
        catch (Exception exception)
        {
            PluginLog.Debug(Module, $"The host key field was not primed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    [OriginalMethod]
    private static uint EncryptOriginal(object instance, uint value) => 0;

    [HookMethod(TargetType, "a", nameof(EncryptOriginal))]
    private static uint Encrypt(object instance, uint value) => Transform(instance, value, true);

    [OriginalMethod]
    private static uint DecryptOriginal(object instance, uint value) => 0;

    [HookMethod(TargetType, "b", nameof(DecryptOriginal))]
    private static uint Decrypt(object instance, uint value) => Transform(instance, value, false);

    private static uint Transform(object instance, uint value, bool encrypt)
    {
        if (instance != null && Ciphers.TryGetValue(instance, out var cipher))
        {
            var result = encrypt ? cipher.Encrypt(value) : cipher.Decrypt(value);
            var calls = Interlocked.Increment(ref _cipherCalls);
            // The uid is account data: the round trip is only logged when account details are opted in.
            if (WpfConfig.LogSensitiveAccountDetails)
                PluginLog.Debug(Module,
                    () => $"Skip32 {(encrypt ? "encrypt" : "decrypt")}: 0x{value:X8} -> 0x{result:X8}, calls={calls}");
            return result;
        }

        WarnOnceMissingCipher();
        try
        {
            return encrypt ? EncryptOriginal(instance, value) : DecryptOriginal(instance, value);
        }
        catch (Exception exception)
        {
            PluginLog.Error(Module, exception,
                encrypt ? "The native Skip32 encryption fallback failed." : "The native Skip32 decryption fallback failed.");
            return value;
        }
    }

    [OriginalMethod]
    private static bool VerifyTokenOriginal(byte[] token, byte[] key) => false;

    /// <summary>
    ///     The native helper encrypts the first sixteen bytes with AES-128-ECB under the supplied key and
    ///     compares the result with the second sixteen bytes; the caller only logs the mismatches.
    /// </summary>
    [HookMethod(TargetType, "c", nameof(VerifyTokenOriginal))]
    private static bool VerifyToken(byte[] token, byte[] key)
    {
        if (token == null || key == null || token.Length < TokenHalfLength * 2 || key.Length < TokenHalfLength)
        {
            PluginLog.Debug(Module,
                () => $"Token check: unsupported input (token={token?.Length ?? 0}, key={key?.Length ?? 0} bytes), using native.");
            return VerifyTokenNative(token, key);
        }

        try
        {
            var block = new byte[TokenHalfLength];
            var expected = new byte[TokenHalfLength];
            var cipherKey = new byte[TokenHalfLength];
            Buffer.BlockCopy(token, 0, block, 0, TokenHalfLength);
            Buffer.BlockCopy(token, TokenHalfLength, expected, 0, TokenHalfLength);
            Buffer.BlockCopy(key, 0, cipherKey, 0, TokenHalfLength);

            var encrypted = AesHelper.AesEcbEncrypt(cipherKey, block);
            if (encrypted == null || encrypted.Length < TokenHalfLength) return VerifyTokenNative(token, key);

            var match = true;
            for (var index = 0; index < TokenHalfLength; index++)
            {
                if (encrypted[index] == expected[index]) continue;
                match = false;
                break;
            }

            var checks = Interlocked.Increment(ref _tokenChecks);
            if (!match) Interlocked.Increment(ref _tokenFailures);
            PluginLog.Debug(Module,
                () => $"Token check: result={match}, pidKey={cipherKey[0]:X2}{cipherKey[1]:X2}, checks={checks}, failures={_tokenFailures}");
            return match;
        }
        catch (Exception exception)
        {
            PluginLog.Warn(Module, $"The managed token check failed: {exception.GetType().Name}: {exception.Message}");
            return VerifyTokenNative(token, key);
        }
    }

    private static bool VerifyTokenNative(byte[] token, byte[] key)
    {
        try
        {
            return VerifyTokenOriginal(token, key);
        }
        catch (Exception exception)
        {
            PluginLog.Error(Module, exception, "The native token check fallback failed.");
            return false;
        }
    }

    private static void AnnounceManagedCipher(int keyLength)
    {
        if (Interlocked.Exchange(ref _announcedManagedCipher, 1) != 0) return;
        // One line per process: this is the switch that removes mcl.common.dll from the token paths.
        PluginLog.Info(Module,
            $"Managed token cipher is active (Skip32 key={keyLength} bytes); the host's native Skip32 and token-check exports are no longer called.");
    }

    private static void WarnOnceMissingCipher()
    {
        if (Interlocked.Exchange(ref _warnedMissingCipher, 1) != 0) return;
        PluginLog.Warn(Module, "Token cipher has no managed key, falling back to the native implementation.");
    }
}
