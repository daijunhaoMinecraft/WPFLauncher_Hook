using Mcl.Core.Dotnetdetour.CoreEngine.Attributes;
using Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;
using WPFLauncher.Common;
using WPFLauncher.Manager.Game.Pipeline;
using WPFLauncher.Model;

namespace Mcl.Core.Dotnetdetour.Features.GameTweaks;

/// <summary>
///     启动管线的角色选择任务(WPFLauncher.Manager.Game.Pipeline.awc)。
///     宿主原本在这里调用 GameM.SelectRole 弹出角色选择窗口; 由 HTTP 启动接口
///     (<see cref="NetGameLauncher" />) 发起的启动改为直接按调用方指定的索引选定角色并继续,
///     其他启动流程保持宿主原行为。
/// </summary>
public class AutoSelectRole : IMethodHook
{
    [OriginalMethod]
    public static void SelectRoleTaskOriginal(avt task, GameM game, BaseWindow owner)
    {
    }

    [HookMethod("WPFLauncher.Manager.Game.Pipeline.awc", "hp", "SelectRoleTaskOriginal")]
    public static void SelectRoleTask(avt task, GameM game, BaseWindow owner)
    {
        if (!NetGameLauncher.TryGetSession(game, out var session))
        {
            SelectRoleTaskOriginal(task, game, owner);
            return;
        }

        NetGameLauncher.ApplyRoleSelection(task, game, session);
    }
}
