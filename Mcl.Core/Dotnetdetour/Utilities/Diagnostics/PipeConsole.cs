using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

/// <summary>
/// Channel console: a separate PowerShell window reads launcher logs from a named pipe. The viewer owns its own
/// console, so closing it only breaks the pipe; the host process is not terminated. Must not use logging.
/// </summary>
internal static class PipeConsole
{
    private const int ConnectTimeoutMilliseconds = 5000;
    private static readonly object Sync = new object();
    private static readonly Encoding Utf8 = new UTF8Encoding(false);
    private static NamedPipeServerStream _pipe;
    private static volatile bool _active;

    public static bool IsActive => _active;

    internal static bool TryStart()
    {
        var name = "mcl-console-" + Process.GetCurrentProcess().Id + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        NamedPipeServerStream pipe = null;
        Process viewer = null;
        try
        {
            pipe = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);
            // cmd's `type` opens the path twice (probe + read), which exhausts a single-instance pipe.
            // A PowerShell NamedPipeClientStream connects exactly once and streams until the pipe closes.
            // Windows 7/8 consoles mishandle code page 65001 and do not interpret ANSI escapes, so the viewer
            // falls back to the system ANSI code page and strips colors there. The pipe always carries UTF-8.
            // PowerShell 2.0 (Windows 7) does not load System.Core, which hosts NamedPipeClientStream.
            var script =
                "Add-Type -AssemblyName System.Core;" +
                "$Host.UI.RawUI.WindowTitle='MCL 日志通道';" +
                "$vt=[Environment]::OSVersion.Version.Major -ge 10;" +
                "if($vt){[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)};" +
                "$p=New-Object IO.Pipes.NamedPipeClientStream('.','" + name + "',[IO.Pipes.PipeDirection]::In);" +
                "$p.Connect(" + ConnectTimeoutMilliseconds + ");" +
                "$r=New-Object IO.StreamReader($p,(New-Object Text.UTF8Encoding($false)));" +
                "if($vt){$b=New-Object char[] 4096;" +
                "while(($n=$r.Read($b,0,$b.Length)) -gt 0){[Console]::Write($b,0,$n)}}" +
                // Legacy consoles: never touch the code page; the host UI writes through WriteConsoleW (UTF-16),
                // and ANSI color escapes are mapped back to native console colors per segment.
                "else{$m=@{'0'='Gray';'31'='DarkRed';'36'='DarkCyan';'37'='Gray';'90'='DarkGray';'91'='Red';" +
                "'92'='Green';'93'='Yellow';'96'='Cyan';'97'='White'};$bg=$Host.UI.RawUI.BackgroundColor;" +
                "while(($l=$r.ReadLine()) -ne $null){$c='Gray';" +
                "foreach($s in [regex]::Split($l,'(\\x1b\\[[0-9;]*m)')){" +
                "if($s -match '^\\x1b\\[([0-9;]*)m$'){$c=$m[$matches[1]];if(-not $c){$c='Gray'}}" +
                "elseif($s){$Host.UI.Write([ConsoleColor]$c,$bg,$s)}};$Host.UI.WriteLine()}};" +
                "Write-Host '';Write-Host '[日志通道已断开，启动器已退出或关闭了管道]';Read-Host '按回车关闭'";
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            // UseShellExecute forces a new console even when the host already owns or inherited one.
            viewer = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                Arguments = "-NoProfile -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = true
            });
            if (viewer == null || !pipe.WaitForConnectionAsync().Wait(ConnectTimeoutMilliseconds))
                throw new TimeoutException("Channel console did not connect.");

            lock (Sync)
            {
                _pipe = pipe;
                _active = true;
            }

            return true;
        }
        catch (Exception)
        {
            try { if (viewer != null && !viewer.HasExited) viewer.Kill(); } catch (Exception) { }
            pipe?.Dispose();
            return false;
        }
        finally
        {
            viewer?.Dispose();
        }
    }

    internal static void Write(string text, ConsoleColor? color = null)
    {
        if (!_active || string.IsNullOrEmpty(text)) return;
        var payload = color.HasValue ? AnsiColor(color.Value) + text + "\u001b[0m" : text;
        var bytes = Utf8.GetBytes(payload);
        lock (Sync)
        {
            if (!_active) return;
            try
            {
                _pipe.Write(bytes, 0, bytes.Length);
                _pipe.Flush();
            }
            catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException ||
                                              exception is InvalidOperationException)
            {
                // The user closed the viewer window. Keep the launcher running and drop further output.
                _active = false;
                try { _pipe.Dispose(); } catch (Exception) { }
                _pipe = null;
            }
        }
    }

    private static string AnsiColor(ConsoleColor color)
    {
        switch (color)
        {
            case ConsoleColor.Red: return "\u001b[91m";
            case ConsoleColor.DarkRed: return "\u001b[31m";
            case ConsoleColor.Yellow: return "\u001b[93m";
            case ConsoleColor.Green: return "\u001b[92m";
            case ConsoleColor.Cyan: return "\u001b[96m";
            case ConsoleColor.DarkCyan: return "\u001b[36m";
            case ConsoleColor.DarkGray: return "\u001b[90m";
            case ConsoleColor.White: return "\u001b[97m";
            default: return "\u001b[37m";
        }
    }
}
