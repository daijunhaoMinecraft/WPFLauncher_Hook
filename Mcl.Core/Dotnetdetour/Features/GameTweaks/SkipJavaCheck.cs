using System.Reflection;
using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using Mcl.Core.Dotnetdetour.Models.Config;
using WPFLauncher.Common;
using WPFLauncher.Manager.Game.Pipeline;
using WPFLauncher.Model;
using WPFLauncher.SQLite;

namespace Mcl.Core.Dotnetdetour.Features.GameTweaks;

public class SkipJavaCheck : IMethodHook
{
    [OriginalMethod]
    public static void CheckComponent(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        
    }
    
    [HookMethod("WPFLauncher.Manager.Game.Pipeline.avl", "hp", "CheckComponent")]
    public static void CheckComponentHook(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        if (WpfConfig.SkipStartJavaFileFullCheck)
        {
            WpfConfig.DefaultLogger.Debug("成功跳过 Component 的检查");
            instance.hs(LTaskOpcode.NEXT);
            return;
        }
        CheckComponent(instance, gameM, baseWindow);
    }
    
    [OriginalMethod]
    public static void FixJava(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        
    }
    
    [HookMethod("WPFLauncher.Manager.Game.Pipeline.avu", "hp", "FixJava")]
    public static void FixJavaHook(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        if (WpfConfig.SkipStartJavaFileFullCheck)
        {
            WpfConfig.DefaultLogger.Debug("成功跳过 Java 文件完整性的检查");
            instance.hs(LTaskOpcode.NEXT);
            return;
        }
        FixJava(instance, gameM, baseWindow);
    }
    
    [OriginalMethod]
    public static void AntiIndulgence(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        
    }
    
    [HookMethod("WPFLauncher.Manager.Game.Pipeline.Task.awp", "hp", "AntiIndulgence")]
    public static void AntiIndulgenceHook(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        WpfConfig.DefaultLogger.Debug("成功跳过 游戏防沉迷 的检查");
        instance.hs(LTaskOpcode.NEXT);
        return;
    }
    
    [OriginalMethod]
    public static void CheckLibraries(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        
    }
    
    [HookMethod("WPFLauncher.Manager.Game.Pipeline.Task.awj", "hp", "CheckLibraries")]
    public static void CheckLibrariesHook(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        if (WpfConfig.SkipStartJavaFileFullCheck)
        {
            WpfConfig.DefaultLogger.Debug("成功跳过 Libraries 完整性的检查");
            instance.hs(LTaskOpcode.NEXT);
            return;
        }
        CheckLibraries(instance, gameM, baseWindow);
    }
    
    [OriginalMethod]
    public static void CheckModAuthority(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        
    }
    
    [HookMethod("WPFLauncher.Manager.Game.Pipeline.Task.awr", "hp", "CheckModAuthority")]
    public static void CheckModAuthorityHook(avt instance, GameM gameM, BaseWindow baseWindow)
    {
        if (WpfConfig.SkipStartJavaFileFullCheck)
        {
            WpfConfig.DefaultLogger.Debug("成功跳过 模组权限 的检查");
            instance.hs(LTaskOpcode.NEXT);
            return;
        }
        CheckModAuthority(instance, gameM, baseWindow);
    }
}