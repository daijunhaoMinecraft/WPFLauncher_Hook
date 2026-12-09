# Dotnetdetour 维护说明

## 职责分层

- `CoreEngine`：Hook 发现、方法替换和原生 detour。保留目标签名、特性和调用约定。
- `Features`：按功能组织宿主适配；不要在这里添加新的窗口实现。
- `Models/Config`：配置注册、转换、校验、迁移和持久化。
- `Models/Entities`：协议与界面数据；历史 `Models.Entity` 命名空间暂时保留。
- `Services/Updates`：两条相互独立的更新轨道 —— 启动器更新（`UpdateManager`：官方 patchlist、断点下载、ext\7z 解压、宿主退出后延迟应用）与 Mcl.Core.dll 自更新（`HookUpdateManager`：GitHub Build/Release、哈希校验、替换后重启）；历史 `Mcl.Core.Updater` 命名空间保留。
- `UI`：所有 MCL 自有窗口、宿主设置页集成和嵌入 Web 页面。
- `Utilities/Diagnostics`：启动器日志策略、线程安全的游戏日志缓冲。
- `Utilities/Crypto` 中的旧 AES API 是 Tools 的兼容转发层，不得复制算法回来。

## 配置契约

1. 在 `WpfConfig` 中定义意义清晰的 PascalCase 字段。
2. 在 `ConfigManager.Registry` 中创建 `ConfigEntry`，用 `nameof(WpfConfig.Xxx)` 指定字段。
3. `ConfigEntry.Key` 是旧 JSON/Web API 契约；重命名字段时不要重命名这个键。
4. UI 和 Web 必须通过 `ConfigManager.Update`/`UpdateFromJson` 写入，不能复制 `GetField + Convert.ChangeType`。
5. 所有输入先验证，再原子替换文件，最后更新运行时字段；保存失败不能发布半个批次。
6. 加载旧文件时，非法单项保留当前值并告警；未知键保留，错误 JSON 不自动覆盖。
7. `WpfConfig.Legacy.cs` 已按明确的 API 清理要求删除；不要恢复旧 C# 属性别名。JSON/Web 旧键仍由注册表保留，外部扩展必须改用新字段并重新编译。版本通过 `WpfConfig.GetVersion()` 读取 DLL 元数据。
8. 不要在配置字段初始化中创建 `Window` 等 DispatcherObject；配置可能首先从后台线程读取。

## 日志约定

- 启动器诊断使用 `LauncherLogging.Debug` 或 NLog `Debug`；请求体、数据包和内部状态不能标为 Info。
- Info 仅用于关键状态，Warn/Error 表示用户可行动的问题；关闭详细日志不应该吞掉真正错误。
- 昂贵的消息格式化优先用 `LauncherLogging.Debug(() => ...)`。
- `EnableVerboseLogging` 控制启动器详细级别；`WriteLauncherLogsToFile` 控制文件目标；二者通过配置入口保存后立即应用。
- 游戏 stdout/stderr 是独立通道，由 `ShowGameLogsInConsole` / `ShowGameLogsWindow` 控制。启动后关闭开关会停止显示，启用捕获/创建窗口可能需要下次启动。
- 不要全局替换或过滤 `Console.Out` 以“修复日志”，否则会误伤宿主与游戏输出。
- 启动器唯一允许的直接 Console 输出是游戏 Hook 中显式开关保护的两处输出。
- `ConsoleMode`（Off/AllocConsole/Pipe）在模块初始化器中由 `ConsoleModes.ReadFromConfig` 提前读取，下次启动生效；`DisableConsole` 文件优先。Pipe 模式由 `PipeConsole` 通过命名管道写入独立 cmd 窗口，只接入 NLog 目标与 `ConsoleOutput`，不替换 `Console.Out`；查看窗口关闭后静默丢弃输出，不结束进程。
- 详细日志不意味着可以输出密码、Cookie、Sauth 等凭据；敏感输出必须受独立的明确选择控制。

## 生命周期

- 设置页创建和窗口操作在 UI Dispatcher 上进行；宿主集成轮询不得同步阻塞后台线程或重复注册。
- 进程日志窗口关闭时停止计时器、清空缓冲、断开对窗口的持有；退出事件后仍可能有最后一批 stdout 回调。
- 不在没有专门回归的情况下改动反作弊、身份适配、网络封包或原生内存逻辑；插件不包含外部调试器、进程隐藏或驱动控制集成。
