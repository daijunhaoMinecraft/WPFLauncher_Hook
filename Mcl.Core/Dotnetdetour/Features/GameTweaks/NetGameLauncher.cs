using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using WPFLauncher.Code;
using WPFLauncher.Common;
using WPFLauncher.Manager;
using WPFLauncher.Manager.Game.Pipeline;
using WPFLauncher.Model;
using WPFLauncher.Network.Protocol;

namespace Mcl.Core.Dotnetdetour.Features.GameTweaks;

/// <summary>
///     HTTP 启动网络游戏(GType.NET_GAME)的桥接。
///     按 entity_id(item_id) 取到宿主的 GameM, 记下调用方指定的角色索引, 再走宿主自己的启动入口
///     arf.l -> aqe.b: 角色选择任务(awc)由 <see cref="AutoSelectRole" /> 直接选定角色并继续,
///     因此接口调用不会停在角色选择窗口上; 启动管线把进程句柄写入 GameM.ProcessId 后再把 PID 返回给调用方。
///     启动管线必须在 UI 线程推进, 等待 PID 的轮询留在调用方线程, 不占用 Dispatcher。
/// </summary>
public static class NetGameLauncher
{
    private const int DefaultTimeoutMs = 60000;
    private const int MaxTimeoutMs = 180000;
    private const int PollIntervalMs = 200;

    /// <summary>等待 PID 期间宿主已经清空启动/运行中游戏多久后判定启动失败。</summary>
    private const int AbortedDetectMs = 5000;

    private static readonly ConcurrentDictionary<string, NetGameLaunchSession> Sessions =
        new(StringComparer.Ordinal);

    private static int _launching;

    /// <summary>
    ///     按 entity_id 启动网络游戏并等待宿主返回进程 PID。
    /// </summary>
    /// <param name="entityId">网络游戏 item_id (与最近游戏列表中的 entity_id 一致)。</param>
    /// <param name="roleIndex">角色索引, 从 0 开始, 对应宿主角色列表顺序。</param>
    /// <param name="timeoutMs">等待 PID 的超时时间, 0 表示使用默认值。</param>
    public static NetGameLaunchResult Launch(string entityId, int roleIndex, int timeoutMs)
    {
        entityId = (entityId ?? string.Empty).Trim();
        if (entityId.Length == 0) return NetGameLaunchResult.Fail("查询字符串必须的参数: entity_id");

        if (roleIndex < 0) roleIndex = 0;
        if (timeoutMs <= 0) timeoutMs = DefaultTimeoutMs;
        if (timeoutMs > MaxTimeoutMs) timeoutMs = MaxTimeoutMs;

        if (Application.Current == null) return NetGameLaunchResult.Fail("WPF 应用未初始化，无法启动游戏");

        // 宿主同时只允许一个启动/运行中的游戏, 这里在进入宿主启动入口前先挡住并发请求,
        // 避免 aqe.b 弹出"只能启动一个游戏"的模态确认框把 HTTP 线程和界面一起卡住。
        if (Interlocked.CompareExchange(ref _launching, 1, 0) != 0)
            return NetGameLaunchResult.Fail("已有启动请求正在处理中，请稍后重试");

        NetGameLaunchSession session = null;
        try
        {
            var loginError = CheckLogin();
            if (loginError != null) return NetGameLaunchResult.Fail(loginError);

            var resolveError = ResolveGame(entityId, out var game);
            if (resolveError != null) return NetGameLaunchResult.Fail(resolveError);

            var prepareError = CheckLaunchable(game, out var previousPid);
            if (prepareError != null) return NetGameLaunchResult.Fail(prepareError);

            var key = string.IsNullOrEmpty(game.GUID) ? entityId : game.GUID;
            session = new NetGameLaunchSession
            {
                Key = key,
                EntityId = entityId,
                RoleIndex = roleIndex
            };
            Sessions[key] = session;

            var result = new NetGameLaunchResult
            {
                error = 0,
                entityId = entityId,
                gameName = game.Name ?? string.Empty,
                roleIndex = roleIndex
            };

            // 宿主的启动管线是同步链, 一直到游戏进程起来才返回; 这里用 BeginInvoke 把它放到 UI 线程排队,
            // HTTP 线程不占用 Dispatcher, 只在下面轮询宿主写回的进程 PID。
            Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    if (azi<arf>.Instance.LaunchOrPlayGame != null)
                    {
                        session.Error = "已有游戏正在启动或运行中，请先退出该游戏后再重试";
                        return;
                    }

                    azi<arf>.Instance.l(game, WPFLauncher.Util.vz.a(true));
                    session.Submitted = true;
                }
                catch (Exception exception)
                {
                    PluginLog.Error("Game", exception, "[NetGame] 调用启动器启动游戏失败");
                    session.Error = $"调用启动器启动游戏失败: {exception.Message}";
                }
            }));

            PluginLog.Debug("Game",
                $"[NetGame] 已提交启动请求: entity_id={entityId}, 角色索引={roleIndex}, timeout={timeoutMs}ms");

            var watch = Stopwatch.StartNew();
            while (true)
            {
                var pid = game.ProcessId;
                if (pid > 0)
                {
                    result.pid = pid;
                    result.roleName = session.RoleName ?? string.Empty;
                    result.message = "启动成功";
                    PluginLog.Info("Game", $"[NetGame] 网络游戏进程已启动: entity_id={entityId}, pid={pid}");
                    return result;
                }

                if (!string.IsNullOrEmpty(session.Error)) return NetGameLaunchResult.Fail(session.Error);

                // 启动入口已经返回/角色已选定, 说明宿主这条启动链要么已经跑完要么提前失败;
                // 此时仍没有"启动中/运行中"的游戏就只能判定失败, 没必要一直等到超时。
                if ((session.Submitted || session.RoleReady.IsSet) && watch.ElapsedMilliseconds > AbortedDetectMs &&
                    IsIdle())
                    return NetGameLaunchResult.Fail("游戏启动流程已结束但未取得进程 PID（启动失败或被取消），请查看启动器日志");

                if (watch.ElapsedMilliseconds > timeoutMs)
                    return NetGameLaunchResult.Fail($"等待游戏进程启动超时（{timeoutMs}ms），请查看启动器日志确认启动进度");

                Thread.Sleep(PollIntervalMs);
            }
        }
        finally
        {
            // 不 Dispose RoleReady: 启动管线可能仍在后台跑并回调本会话, 标志只被读取, 交给 GC 回收。
            if (session != null) Sessions.TryRemove(session.Key, out _);

            Interlocked.Exchange(ref _launching, 0);
        }
    }

    #region 角色选择

    /// <summary>启动管线角色选择任务(awc)使用: 判断本次启动是否由 HTTP 接口发起。</summary>
    internal static bool TryGetSession(GameM game, out NetGameLaunchSession session)
    {
        session = null;
        if (game == null || string.IsNullOrEmpty(game.GUID)) return false;
        return Sessions.TryGetValue(game.GUID, out session);
    }

    /// <summary>
    ///     启动管线角色选择任务(awc)使用: 选定调用方指定的角色索引后继续管线; 角色列表未加载时先向服务器查询。
    /// </summary>
    internal static void ApplyRoleSelection(avt task, GameM game, NetGameLaunchSession session)
    {
        try
        {
            var roles = game.RoleList;
            if (roles != null && roles.Count > 0)
            {
                ContinueWithRole(task, game, session);
                return;
            }

            PluginLog.Debug("Game", $"[NetGame] 角色列表为空, 向服务器查询角色: entity_id={game.GUID}");
            aeu.a(game.Type, game.GUID, response => RunOnUiThread(() => ApplyRoleList(task, game, session, response)));
        }
        catch (Exception exception)
        {
            PluginLog.Error("Game", exception, "[NetGame] 自动选择角色失败");
            session.Error = $"自动选择角色失败: {exception.Message}";
            task.hs(LTaskOpcode.CANCEL);
        }
    }

    private static void ApplyRoleList(avt task, GameM game, NetGameLaunchSession session,
        EntityListResponse<RoleEntity> response)
    {
        try
        {
            var entities = response?.entities;
            if (entities == null || entities.Count == 0)
            {
                session.Error = "该网络游戏没有可用角色，请先在启动器中创建角色";
                PluginLog.Warn("Game", $"[NetGame] 角色查询结果为空: entity_id={game.GUID}");
                task.hs(LTaskOpcode.CANCEL);
                return;
            }

            if (game.RoleList == null) game.RoleList = new ObservableCollection<aio>();
            game.RoleList.Clear();
            foreach (var entity in entities)
                game.RoleList.Add(new aio(entity.entity_id, entity.name, entity.create_time, entity.expire_time));

            ContinueWithRole(task, game, session);
        }
        catch (Exception exception)
        {
            PluginLog.Error("Game", exception, "[NetGame] 处理角色列表失败");
            session.Error = $"处理角色列表失败: {exception.Message}";
            task.hs(LTaskOpcode.CANCEL);
        }
    }

    private static void ContinueWithRole(avt task, GameM game, NetGameLaunchSession session)
    {
        var roles = game.RoleList;
        if (roles == null || roles.Count == 0)
        {
            session.Error = "该网络游戏没有可用角色，请先在启动器中创建角色";
            task.hs(LTaskOpcode.CANCEL);
            return;
        }

        if (session.RoleIndex >= roles.Count)
        {
            session.Error = $"角色索引超出范围: 共有 {roles.Count} 个角色，可用索引 0-{roles.Count - 1}";
            PluginLog.Warn("Game", $"[NetGame] {session.Error} (entity_id={game.GUID})");
            task.hs(LTaskOpcode.CANCEL);
            return;
        }

        var role = roles[session.RoleIndex];
        game.SelectedRole = role;
        session.RoleName = role?.Name ?? string.Empty;
        session.RoleReady.Set();

        PluginLog.Debug("Game",
            $"[NetGame] 已按索引选定角色: index={session.RoleIndex}, name={session.RoleName}, entity_id={game.GUID}");
        task.hs(LTaskOpcode.NEXT);
    }

    private static void RunOnUiThread(Action action)
    {
        if (action == null) return;
        try
        {
            if (Application.Current == null)
            {
                action();
                return;
            }

            // ThreadManager.d 在主线程上直接执行, 否则 BeginInvoke 到 Dispatcher。
            azi<ThreadManager>.Instance.d(action);
        }
        catch (Exception exception)
        {
            PluginLog.Error("Game", exception, "[NetGame] 回到 UI 线程失败");
        }
    }

    #endregion

    #region 目标游戏解析

    private static bool IsIdle()
    {
        try
        {
            return azi<arf>.Instance.LaunchOrPlayGame == null;
        }
        catch (Exception exception)
        {
            PluginLog.Debug("Game", $"[NetGame] 读取宿主启动状态失败: {exception.Message}");
            return false;
        }
    }

    private static string CheckLogin()
    {
        try
        {
            var userId = azi<arj>.Instance?.User?.Id;
            return string.IsNullOrEmpty(userId) ? "启动器尚未登录，无法启动网络游戏" : null;
        }
        catch (Exception exception)
        {
            PluginLog.Debug("Game", $"[NetGame] 读取登录状态失败: {exception.Message}");
            return "启动器尚未登录，无法启动网络游戏";
        }
    }

    private static string ResolveGame(string entityId, out GameM game)
    {
        game = null;

        // 最近游戏/自定义服务器可能不在服务器端存在, 优先复用宿主已缓存的 GameM。
        // arf.b(string) 就是宿主按 GUID 查缓存字典的入口。
        try
        {
            game = azi<arf>.Instance.b(entityId);
        }
        catch (Exception exception)
        {
            PluginLog.Debug("Game", $"[NetGame] 读取宿主游戏缓存失败: {exception.Message}");
        }

        if (game == null)
            try
            {
                PluginLog.Debug("Game", $"[NetGame] 缓存中未找到网络游戏, 向服务器查询: entity_id={entityId}");
                game = azi<arf>.Instance.d(entityId);
            }
            catch (Exception exception)
            {
                return $"查询网络游戏信息失败: {exception.Message}";
            }

        if (game == null) return $"未找到 entity_id 为 {entityId} 的网络游戏，请确认该游戏存在";

        if (game.Type != GType.NET_GAME) return $"entity_id {entityId} 不是网络游戏 (GType={game.Type})";

        return null;
    }

    /// <summary>
    ///     启动前的状态检查: 目标游戏不能已在运行, 并且清掉上一次启动遗留的进程 PID,
    ///     否则等待循环会把旧 PID 当成本次启动的结果返回。
    /// </summary>
    private static string CheckLaunchable(GameM game, out int previousPid)
    {
        previousPid = game.ProcessId;
        if (game.Status == GStatus.PLAYING || game.Status == GStatus.LAUNCHING)
            return $"该网络游戏当前状态为 {game.Status}，请先退出该游戏后再重试";

        if (previousPid > 0 && IsProcessAlive(previousPid))
            return $"该网络游戏的进程仍在运行 (pid={previousPid})，请先退出该游戏后再重试";

        // 宿主只在新进程启动成功后覆盖 ProcessId, 启动前清零才能可靠区分旧值。
        game.ProcessId = 0;
        return null;
    }

    private static bool IsProcessAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            // 进程已退出。
            return false;
        }
        catch (Exception exception)
        {
            PluginLog.Debug("Game", $"[NetGame] 检查进程 {pid} 状态失败: {exception.Message}");
            return false;
        }
    }

    #endregion
}

/// <summary>一次 HTTP 启动请求的角色选择状态, 由启动管线角色选择任务消费。</summary>
internal sealed class NetGameLaunchSession
{
    public string Key;
    public string EntityId;
    public int RoleIndex;
    public string RoleName;
    public string Error;

    /// <summary>宿主启动入口 arf.l 已返回 (不代表启动成功, 只代表这条同步链跑完)。</summary>
    public volatile bool Submitted;

    public readonly ManualResetEventSlim RoleReady = new(false);
}

/// <summary>HTTP 启动网络游戏的返回数据。</summary>
public sealed class NetGameLaunchResult
{
    public int error { get; set; }
    public string message { get; set; } = string.Empty;
    public int pid { get; set; }
    public string entityId { get; set; } = string.Empty;
    public string gameName { get; set; } = string.Empty;
    public int roleIndex { get; set; }
    public string roleName { get; set; } = string.Empty;

    internal static NetGameLaunchResult Fail(string message)
    {
        return new NetGameLaunchResult { error = 1, message = message ?? string.Empty };
    }
}
