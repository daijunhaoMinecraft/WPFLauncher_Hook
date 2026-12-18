using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Mcl.Core.Dotnetdetour.Models.Entities;
using Mcl.Core.Dotnetdetour.Models.Entity;
using Net.Nekocurit.Cipher;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using WPFLauncher.Code;
using WPFLauncher.Network.Protocol.LobbyGame;
using WPFLauncher.View.UI;

namespace Mcl.Core.Dotnetdetour.Models.Config;

public class WpfConfig
{
    public static string GetVersion() => typeof(WpfConfig).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(WpfConfig).Assembly.GetName().Version.ToString();
    public static string DefaultWebSocketAddress = "ws://*:4600/websocket";
    public static string DefaultHttpAddress = "http://*:4600/";
    public static int HttpPort = 4600;
    public static bool CookieLoginWithoutMpay = false;
    public static string LastChatResponse = string.Empty;
    public static bool SkipBedrockUpdates = false;
    public static bool EnableVerboseLogging = false;
    public static EntityResponse<LobbyGameRoomEntity> RoomInfo = null;
    public static string Password = string.Empty;
    public static string MacAddress = string.Empty;
    public static string RandomMacAddress = string.Empty;
    public static bool Use64BitBedrock = true;
    public static JArray ReceivedMessages = new();
    public static bool EnableRoomBlacklist = false;
    public static readonly object RoomBlacklistSync = new object();
    public static List<string> RoomBlacklist = new();
    public static List<string> RegexBlacklist = new();
    public static int MaxRoomCount = 16;
    public static bool IsLoggedIn = false;

    public static string ServerListUrl = "https://x19.update.netease.com/serverlist/release.json";
    public static Uri ServerListUri = new(ServerListUrl);
    public static JObject ServerList = new();

    public static readonly object RoomPlayerListSync = new object();
    public static JArray RoomPlayerList = new();
    public static long JoinOrCreateTime = 0;

    /// <summary>
    ///     房间运行态 (成员列表/黑名单/接收记录) 的跨线程同步点: 网络收包线程与 Web 请求线程都会读写这些字段,
    ///     锁内只做内存操作, 不要在持有时调用宿主 UI、网络请求或事件处理器。
    /// </summary>
    public static readonly object RoomStateSync = new object();

    /// <summary>接收记录上限: Web 端只读取最近记录, 不设上限会随运行时间一直增长。</summary>
    public const int MaxReceivedMessages = 200;

    private static readonly object ReceivedMessagesSync = new object();
    public static string LauncherRootDirectory = Directory.GetCurrentDirectory();
    public static bool EnableWebServer = false;
    public static bool UseCustomServerAddress = false;
    public static bool HasSelectedServerAddress = true;
    public static bool SkipExitConfirmation = true;
    public static int JoinRetryCount = 0;
    public static string JavaGamePath = string.Empty;
    public static bool OptimizeMemoryBeforeLaunch = false;
    public static bool LogSensitiveAccountDetails = false;
    public static bool ShowStartupLogo = true;
    // Off / AllocConsole / Pipe; read again at module initialization, so changes apply on next launch.
    public static string ConsoleMode = Mcl.Core.Dotnetdetour.Utilities.Diagnostics.ConsoleModes.AllocConsole;

    // 美化
    public static bool EnableChatNotifications = false;

    // threading Download Config
    public static int DownloadWorkerCount = 8;
    public static bool EnableParallelDownloads = false;
    public static int ParallelDownloadThresholdMb = 30;
    // 空值由 ConfigManager 解析为 <下载目录>\MinecraftBENetease 并自动创建。
    public static string BedrockDirectory = string.Empty;
    public static bool EnableBedrockCacheCleanup = false;
    public static bool EnableBedrockMcpCopy = false;
    public static string BedrockPackcacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MinecraftPE_Netease", "packcache");
    public static string BedrockCacheFileNames = "play.entity.json\nplayer.animation_controllers.json\nplayer.animation.json\n"
        + "diamond_sword.json\ngold_sword.json\niron_sword.json\nnetherite_sword.json\nstone_sword.json\nwooden_sword.json";
    public static string BedrockCacheFolderNames = "attachables";
    public static int BedrockCacheDurationSeconds = 50;
    public static string BedrockMcpSources = string.Empty;
    public static bool KeepWindowsOnTop = false;

    // Advanced
    public static bool EnableModInjection = false;
    // 实验性浏览器后端：默认关闭以保持 CefSharp；开启后使用系统 WebView2 Runtime，重启生效。
    public static bool UseWebView2 = false;

    public static bool WriteLauncherLogsToFile = true;
    
    // 跳过 Java 游戏完整性检查(谨慎开启)
    public static bool SkipStartJavaFileFullCheck = false;

    // custom Settings
    public static bool EnableBedrockClientSelection = false;
    public static bool EnableAlternativeAccountLogin = false;
    public static bool UseAccountManagerLogin = false;
    public static bool EnableAdvancedSaveManager = true;
    // 本地联机云存档: 右侧入口、游戏退出后的上传确认与自动上传
    public static bool EnableLanCloudSave = true;
    // 用 MCL 房间管理窗口替换启动器自带的联机大厅房间窗口(房间信息/密码/玩家/存档入口)
    public static bool UseMclRoomManagementWindow = true;

    public static bool PreserveResourcePacks = false;
    public static bool PreserveGameConfig = false;
    public static bool PreserveShaderPacks = false;

    // LanGame Settings
    public static bool EnablePortForwarding = false;
    public static bool EnableVirtualNetwork = false;

    // Java Settings
    public static string CustomJvmArguments = string.Empty;
    public static bool UseJavaExe = false;
    // false 时沿用宿主 td.c 原方法返回的游戏目录；true 时忽略原方法，始终使用下载目录下的 Game\.minecraft
    public static bool ForceMinecraftPath = false;

    // 调试用途：java(w).exe 启动后先挂起指定秒数再恢复，默认关闭、默认 3 秒
    public static bool EnableJavaStartupFreeze = false;
    public static int JavaStartupFreezeSeconds = 3;

    public static Logger DefaultLogger = LogManager.GetCurrentClassLogger();
    public static List<FriendStatus> FriendStatuses = new();

    // Custom Recent Server
    public static List<Tuple<string, NetGameResponse>> CustomRecentServers = new();
    public static bool IsJoiningCustomServer = false;
    public static bool ShowCustomServers = false;

    // Filter
    public static string LanNicknameFilterKeywords = string.Empty;
    public static List<string> LanNicknameFilters = new List<string>();

    public static bool ShowGameLogsInConsole = false;
    public static bool ShowGameLogsWindow = false;

    public static Skip32Cipher SharedUidCipher = new();

    // 测试模式, 在此模式下将会保持使用第一个账号管理器去登录账号到启动器主界面
    public static bool TestMode = false;


    public static CustomLoadingWindow LoginLoadingWindow;

    private static string RoomConfigPath(string fileName) =>
        Path.Combine(LauncherRootDirectory, "RoomConfig", fileName);

    public static List<string> GetRoomBlacklistSnapshot()
    {
        lock (RoomBlacklistSync) return new List<string>(RoomBlacklist ?? new List<string>());
    }

    public static bool IsRoomBlacklisted(string userId)
    {
        lock (RoomBlacklistSync) return RoomBlacklist != null && RoomBlacklist.Contains(userId);
    }

    public static bool AddRoomBlacklistUser(string userId)
    {
        lock (RoomBlacklistSync)
        {
            if (RoomBlacklist == null) RoomBlacklist = new List<string>();
            if (RoomBlacklist.Contains(userId)) return false;
            RoomBlacklist.Add(userId);
            return true;
        }
    }

    public static bool RemoveRoomBlacklistUser(string userId)
    {
        lock (RoomBlacklistSync) return RoomBlacklist != null && RoomBlacklist.Remove(userId);
    }

    public static void ReplaceRoomBlacklist(IEnumerable<string> userIds)
    {
        var replacement = userIds == null ? new List<string>() : new List<string>(userIds);
        lock (RoomBlacklistSync) RoomBlacklist = replacement;
    }

    public static JArray GetRoomPlayerListSnapshot()
    {
        lock (RoomPlayerListSync) return RoomPlayerList == null ? new JArray() : (JArray)RoomPlayerList.DeepClone();
    }

    public static void WriteRoomBlacklist()
    {
        lock (RoomBlacklistSync)
            WriteList("BlackList.json", RoomBlacklist == null ? new List<string>() : new List<string>(RoomBlacklist));
    }

    public static void WriteRegexBlacklist() => WriteList("RegexBlackList.json", RegexBlacklist);
    public static void ReadRoomBlacklist()
    {
        lock (RoomBlacklistSync) RoomBlacklist = ReadList("BlackList.json");
    }
    public static void ReadRegexBlacklist() => RegexBlacklist = ReadList("RegexBlackList.json");

    public static string RoomBlacklistPath => RoomConfigPath("BlackList.json");
    public static string RegexBlacklistPath => RoomConfigPath("RegexBlackList.json");

    /// <summary>追加一条接收记录并裁剪到上限, 写入端唯一入口。</summary>
    public static void AddReceivedMessage(JToken message)
    {
        if (message == null) return;
        lock (ReceivedMessagesSync)
        {
            ReceivedMessages.Add(message);
            while (ReceivedMessages.Count > MaxReceivedMessages) ReceivedMessages.RemoveAt(0);
        }
    }

    /// <summary>接收记录快照: 交给 Web 线程序列化, 避免与写入线程共用同一个 JArray。</summary>
    public static JArray SnapshotReceivedMessages()
    {
        var snapshot = new JArray();
        lock (ReceivedMessagesSync)
        {
            foreach (var message in ReceivedMessages) snapshot.Add(message.DeepClone());
        }

        return snapshot;
    }

    /// <summary>房间成员列表快照, 用于 HTTP/WebSocket 序列化。</summary>
    public static JArray SnapshotRoomPlayerList()
    {
        var snapshot = new JArray();
        lock (RoomStateSync)
        {
            foreach (var player in RoomPlayerList ?? new JArray()) snapshot.Add(player.DeepClone());
        }

        return snapshot;
    }

    private static void WriteList(string fileName, List<string> values) =>
        AtomicFile.WriteAllText(RoomConfigPath(fileName), JsonConvert.SerializeObject(values ?? new List<string>()));

    private static List<string> ReadList(string fileName)
    {
        var path = RoomConfigPath(fileName);
        if (!File.Exists(path))
        {
            WriteList(fileName, new List<string>());
            return new List<string>();
        }

        try
        {
            return JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(path)) ?? new List<string>();
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                          exception is JsonException)
        {
            DefaultLogger.Warn("无法读取房间列表，保留原文件: " + fileName);
            return new List<string>();
        }
    }
}
