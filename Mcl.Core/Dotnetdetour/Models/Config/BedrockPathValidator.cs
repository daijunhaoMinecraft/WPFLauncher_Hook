using System;
using System.IO;
using System.Linq;
using WPFLauncher.Util;

namespace Mcl.Core.Dotnetdetour.Models.Config;

public static class BedrockPathValidator
{
    private const string DefaultDirectoryName = "MinecraftBENetease";
    public const string HelpText = "请选择客户端的上级目录，目录结构应为：<选择的文件夹>\\<客户端名称文件夹>\\Minecraft.Windows.exe。不是直接选择 exe 所在文件夹。留空将自动使用 MCLDownload\\MinecraftBENetease 并创建该文件夹。";

    public static void Validate(string directory)
    {
        try
        {
            if (Directory.Exists(directory) && Directory.EnumerateDirectories(directory)
                    .Any(child => File.Exists(Path.Combine(child, "Minecraft.Windows.exe")))) return;
            if (Directory.Exists(directory) && IsDefaultDirectory(directory)) return;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new ArgumentException("无法读取基岩版目录。" + HelpText, exception);
        }

        throw new ArgumentException(HelpText);
    }

    internal static string GetDefaultDirectory()
    {
        var downloadDirectory = td.n;
        if (string.IsNullOrWhiteSpace(downloadDirectory))
            throw new InvalidOperationException("无法确定启动器下载目录。");
        return Path.Combine(downloadDirectory, DefaultDirectoryName);
    }

    internal static string EnsureDefaultDirectory()
    {
        var directory = GetDefaultDirectory();
        Directory.CreateDirectory(directory);
        return directory;
    }

    internal static bool IsDefaultDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return false;
        try
        {
            var expected = Path.GetFullPath(GetDefaultDirectory())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var actual = Path.GetFullPath(directory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException ||
                                          exception is PathTooLongException || exception is IOException ||
                                          exception is UnauthorizedAccessException ||
                                          exception is InvalidOperationException ||
                                          exception is TypeInitializationException)
        {
            return false;
        }
    }
}
