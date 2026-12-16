using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.Features.GameTweaks;

/// <summary>
///     Debug aid: suspends a freshly started java(w).exe game process for a few seconds and then resumes it.
/// </summary>
/// <remarks>
///     The launcher starts the process inside the original <c>WPFLauncher.Util.wd.a</c> call, so the outer hook
///     can only suspend it after <see cref="Process.Start()" /> returned. The resume delay runs on a background
///     thread; keeping the <see cref="Process" /> instance referenced also keeps its native handle alive until the
///     process is resumed, even if the host drops its own reference in the meantime.
/// </remarks>
internal static class JavaStartupFreeze
{
    private const int MinimumSeconds = 1;
    private const int MaximumSeconds = 60;

    internal static void Suspend(Process process, int seconds)
    {
        if (process == null) return;
        if (seconds < MinimumSeconds) seconds = MinimumSeconds;
        if (seconds > MaximumSeconds) seconds = MaximumSeconds;

        IntPtr processHandle;
        int processId;
        try
        {
            // The handle comes from CreateProcess, so it identifies this process even if the id is reused.
            processHandle = process.Handle;
            processId = process.Id;
        }
        catch (InvalidOperationException)
        {
            PluginLog.Debug("Game", "[调试] Java 进程尚未启动，跳过启动冻结。");
            return;
        }
        catch (Exception exception)
        {
            PluginLog.Warn("Game", $"[调试] 无法获取 Java 进程句柄，跳过启动冻结: {exception.GetType().Name}: {exception.Message}");
            return;
        }

        var suspendStatus = NtSuspendProcess(processHandle);
        if (suspendStatus != 0)
        {
            PluginLog.Warn("Game", $"[调试] 冻结 Java 进程失败 (pid={processId}, NTSTATUS=0x{suspendStatus:X8})。");
            return;
        }

        PluginLog.Info("Game", $"[调试] 已冻结 Java 进程 {seconds} 秒 (pid={processId})，便于附加调试器。");

        var resumeThread = new Thread(() => Resume(process, processHandle, processId, seconds))
        {
            IsBackground = true,
            Name = "MclJavaStartupFreezeResume"
        };

        try
        {
            resumeThread.Start();
        }
        catch (Exception exception)
        {
            PluginLog.Error("Game", exception, "[调试] 无法创建恢复 Java 进程的后台线程，正在立即恢复。");
            Resume(process, processHandle, processId, 0);
        }
    }

    private static void Resume(Process process, IntPtr processHandle, int processId, int seconds)
    {
        try
        {
            if (seconds > 0) Thread.Sleep(TimeSpan.FromSeconds(seconds));

            var resumeStatus = NtResumeProcess(processHandle);
            if (resumeStatus == 0)
            {
                PluginLog.Info("Game", $"[调试] Java 进程已恢复 (pid={processId})。");
                return;
            }

            bool exited;
            try
            {
                exited = process.HasExited;
            }
            catch (Exception)
            {
                exited = true;
            }

            if (exited)
                PluginLog.Debug("Game", $"[调试] Java 进程在恢复前已结束 (pid={processId})。");
            else
                PluginLog.Error("Game",
                    $"[调试] 恢复 Java 进程失败 (pid={processId}, NTSTATUS=0x{resumeStatus:X8})，进程可能仍处于冻结状态。");
        }
        catch (Exception exception)
        {
            PluginLog.Error("Game", exception, "[调试] 恢复 Java 进程时发生异常。");
        }
    }

    [DllImport("ntdll.dll")]
    private static extern uint NtSuspendProcess(IntPtr processHandle);

    [DllImport("ntdll.dll")]
    private static extern uint NtResumeProcess(IntPtr processHandle);
}
