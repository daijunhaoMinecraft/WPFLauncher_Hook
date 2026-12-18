using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using System;
using System.IO;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Utils;
using WPFLauncher.Model;
using WPFLauncher.Util;

namespace Mcl.Core.Dotnetdetour.Features.GameTweaks;

public class MinecraftPath : IMethodHook
{
    // 占位方法签名必须与 Hook 参数一致，否则引擎找不到占位方法，原方法不会被调用
    [OriginalMethod]
    private static string ChangeMinecraftPath(GameVersion version)
    {
        return "";
    }

    [HookMethod("WPFLauncher.Util.td", "c", "ChangeMinecraftPath")]
    public static string GetMinecraftPath(GameVersion version = GameVersion.NONE)
    {
        var originalMinecraftPath = ChangeMinecraftPath(version);
        if (!WpfConfig.ForceMinecraftPath) return originalMinecraftPath;

        var forcedMinecraftPath = Path.Combine(new[] { td.n, "Game", ".minecraft" });
        PluginLog.Debug("Game", () => "强制使用 .minecraft 文件夹: " + forcedMinecraftPath);
        return forcedMinecraftPath;
    }

    [HookMethod("WPFLauncher.Util.wg", "ac", null)]
    public static bool CheckPermission(string directory)
    {
        PluginLog.Info("Game", $"开始检查目录状态: \"{directory}\"");

        // 1. 检查路径字符串是否为空
        if (string.IsNullOrWhiteSpace(directory))
        {
            PluginLog.Error("Game", "检查失败: 传入的路径为空或全是空格。");
            return false;
        }

        try
        {
            // 2. 检查路径是否正常（格式是否合法）
            var fullPath = Path.GetFullPath(directory);
            PluginLog.Info("Game", $"路径格式验证通过，绝对路径为: {fullPath}");

            // 3. 检查目录是否存在
            if (!Directory.Exists(fullPath))
            {
                PluginLog.Warn("Game", $"目录不存在: {fullPath}");
                return false;
            }

            PluginLog.Info("Game", "目录存在，准备检查访问权限...");

            // 4. 检查是否可访问 (尝试读取目录信息)
            Directory.GetDirectories(fullPath);
            PluginLog.Info("Game", "目录读取权限正常，准备检查写入权限...");

            // 5. 检查是否可写入 (尝试创建并删除临时文件)
            var tempFilePath = Path.Combine(fullPath, Guid.NewGuid().ToString("N") + ".tmp");
            using (var fs = new FileStream(tempFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096,
                       FileOptions.DeleteOnClose))
            {
                fs.WriteByte(0);
            }

            // 全通过
            PluginLog.Info("Game", "检查完成！该目录状态正常，允许访问及写入。");
            return true;
        }
        catch (UnauthorizedAccessException ex)
        {
            PluginLog.Error("Game", $"权限不足，拒绝访问 (请检查是否需要管理员权限): {ex.Message}");
            return false;
        }
        catch (PathTooLongException)
        {
            PluginLog.Error("Game", "路径字符串太长，系统无法处理。");
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            PluginLog.Error("Game", "找不到该驱动器或路径中的某一层文件夹。");
            return false;
        }
        catch (NotSupportedException)
        {
            PluginLog.Error("Game", "路径格式不受支持 (可能包含了无效的驱动器盘符)。");
            return false;
        }
        catch (IOException ex)
        {
            PluginLog.Error("Game", $"发生 IO 错误 (可能是磁盘已满，或网络共享断开): {ex.Message}");
            return false;
        }
        catch (ArgumentException)
        {
            PluginLog.Error("Game", "路径包含非法字符 (例如 < > | 等)。");
            return false;
        }
        catch (Exception ex)
        {
            PluginLog.Error("Game", $"发生未知异常: {ex.Message}");
            return false;
        }
    }

    [HookMethod("WPFLauncher.Util.td", "i")]
    private static string InitializeBedrockPath()
    {
        var userSelectPath = WpfConfig.BedrockDirectory;
        if (string.IsNullOrWhiteSpace(userSelectPath)) return UseDefaultBedrockPath();
        if (CheckPermission(userSelectPath))
        {
            WpfConfig.BedrockDirectory = userSelectPath;
            return userSelectPath;
        }

        var regGetPath = RegistryHelper.GetValue("MinecraftBENeteasePath");
        if (CheckPermission(regGetPath))
        {
            WpfConfig.BedrockDirectory = regGetPath;
            return regGetPath;
        }

        PluginLog.Warn("Game", $"MinecraftBENeteasePath not valid permission: {regGetPath} | {userSelectPath}");
        return UseDefaultBedrockPath();
    }

    private static string UseDefaultBedrockPath()
    {
        try
        {
            var result = BedrockPathValidator.EnsureDefaultDirectory();
            RegistryHelper.SetValue("MinecraftBENeteasePath", result);
            WpfConfig.BedrockDirectory = result;
            PluginLog.Debug("Game", () => "使用默认基岩版目录: " + result);
            return result;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                          exception is ArgumentException || exception is NotSupportedException ||
                                          exception is InvalidOperationException ||
                                          exception is TypeInitializationException ||
                                          exception is System.Security.SecurityException)
        {
            PluginLog.Error("Game", exception, "无法创建默认基岩版目录。");
            return string.Empty;
        }
    }
}
