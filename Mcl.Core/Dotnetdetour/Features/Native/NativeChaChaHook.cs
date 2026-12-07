using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using Mcl.Core.Tools;

namespace Mcl.Core.Dotnetdetour.Features.Native;

/// <summary>
///     Replaces the host's native ChaCha contexts (<c>WPFLauncher.Util.ChaCha.xg</c>) with the managed
///     <see cref="ChaChaStreamCipher" />.
/// </summary>
/// <remarks>
///     The native context keeps nothing but the key-stream state: the constructor copies a 32-byte key,
///     installs the fixed nonce <c>163 NetEase\n</c>, starts the block counter at zero and stores the
///     round count; Process then XORs the caller's buffer in place. The managed equivalent therefore
///     lives in a weak table keyed by the host instance, the native handle stays zero and the finalizer
///     never reaches into mcl.common.dll. Instances that could not be taken over keep the native path,
///     so a context created before the hooks were installed still runs the original implementation.
/// </remarks>
internal sealed class NativeChaChaHook : IMethodHook
{
    private const string TargetType = "WPFLauncher.Util.ChaCha.xg";

    private const string Module = "ChaCha";

    private static readonly ConditionalWeakTable<object, ChaChaStreamCipher> Contexts =
        new ConditionalWeakTable<object, ChaChaStreamCipher>();

    private static int _warnedInvalidKey;

    private static int _warnedInvalidRounds;

    private static int _warnedMissingContext;

    private static int _announcedManagedContext;

    private static int _activeContexts;

    private static int _xorCalls;

    private static long _xorBytes;

    [OriginalMethod]
    private static void CreateContextOriginal(object instance, uint rounds, byte[] key)
    {
    }

    [HookMethod(TargetType, ".ctor", nameof(CreateContextOriginal))]
    private static void CreateContext(object instance, uint rounds, byte[] key)
    {
        if (instance == null) return;
        if (key == null || key.Length < ChaChaStreamCipher.KeySize)
        {
            WarnOnce(ref _warnedInvalidKey,
                $"ChaCha context received {key?.Length ?? 0} key bytes, the native core needs {ChaChaStreamCipher.KeySize}; using the native implementation.");
            CreateContextOriginal(instance, rounds, key);
            return;
        }

        ChaChaStreamCipher cipher;
        try
        {
            cipher = new ChaChaStreamCipher(rounds, CopyKey(key));
        }
        catch (ArgumentOutOfRangeException)
        {
            WarnOnce(ref _warnedInvalidRounds,
                $"ChaCha context received the unsupported round count {rounds}; using the native implementation.");
            CreateContextOriginal(instance, rounds, key);
            return;
        }

        Contexts.Remove(instance);
        Contexts.Add(instance, cipher);

        var active = Interlocked.Increment(ref _activeContexts);
        AnnounceManagedContext(rounds, active);
        PluginLog.Debug(Module, () => $"ChaCha context created: rounds={rounds}, active={active}");
    }

    [OriginalMethod]
    private static void ProcessOriginal(object instance, byte[] data)
    {
    }

    [HookMethod(TargetType, "Process", nameof(ProcessOriginal))]
    private static void Process(object instance, byte[] data)
    {
        if (data == null || data.Length == 0) return;

        if (instance != null && Contexts.TryGetValue(instance, out var cipher))
        {
            cipher.XorKeyStream(data, 0, data.Length);
            var calls = Interlocked.Increment(ref _xorCalls);
            var totalBytes = Interlocked.Add(ref _xorBytes, data.Length);
            PluginLog.Debug(Module,
                () => $"ChaCha xor: bytes={data.Length}, calls={calls}, totalBytes={totalBytes}, block={cipher.BlockCounter}, streamOffset={cipher.KeyStreamOffset}");
            return;
        }

        WarnOnce(ref _warnedMissingContext,
            "ChaCha context has no managed state, falling back to the native implementation.");
        try
        {
            ProcessOriginal(instance, data);
        }
        catch (Exception exception)
        {
            // Never unwind into the caller's packet pipeline: the host then fails its own framing
            // check on the untouched buffer instead of taking the send path down.
            PluginLog.Error(Module, exception, "The native ChaCha fallback failed; the buffer stays untouched.");
        }
    }

    [OriginalMethod]
    private static void FinalizeOriginal(object instance)
    {
    }

    /// <summary>
    ///     The native finalizer calls FreeMemory on the handle the constructor allocated. The managed
    ///     context allocates nothing native, so the finalizer only drops the table entry and never calls
    ///     into mcl.common.dll.
    /// </summary>
    [HookMethod(TargetType, "Finalize", nameof(FinalizeOriginal))]
    private static void FinalizeContext(object instance)
    {
        if (instance == null) return;
        if (!Contexts.Remove(instance)) return;

        var active = Interlocked.Decrement(ref _activeContexts);
        PluginLog.Debug(Module, () => $"ChaCha context released: active={active}");
    }

    private static void AnnounceManagedContext(uint rounds, int active)
    {
        if (Interlocked.Exchange(ref _announcedManagedContext, 1) != 0) return;
        // One line per process: this is the switch that removes mcl.common.dll from the LAN paths.
        PluginLog.Info(Module,
            $"Managed ChaCha is active (rounds={rounds}, active={active}); the host's native ChaCha exports are no longer called.");
    }

    private static byte[] CopyKey(byte[] key)
    {
        if (key.Length == ChaChaStreamCipher.KeySize) return key;
        var copy = new byte[ChaChaStreamCipher.KeySize];
        Buffer.BlockCopy(key, 0, copy, 0, copy.Length);
        return copy;
    }

    private static void WarnOnce(ref int flag, string message)
    {
        if (Interlocked.Exchange(ref flag, 1) == 0) PluginLog.Warn(Module, message);
    }
}
