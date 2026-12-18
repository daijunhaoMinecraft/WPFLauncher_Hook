# 项目维护约定

## 项目概况

- `Mcl.Core` 是注入网易 MC 启动器宿主 `WPFLauncher.exe` 的插件：**.NET Framework 4.8、x86、WPF 类库**（同时启用 WinForms），不是独立 WPF 应用。
- 唯一发布产物是 `Mcl.Core.dll`；组网用的 `wintun.dll`、4399 验证码模板、Web 页面和 `Mono.Cecil.dll` 都以嵌入资源编入。
- 解决方案：`Mcl.Core.sln`；主项目：`Mcl.Core/Mcl.Core.csproj`；诊断/测试：`tests/`；脚本：`scripts/`；CI：`.github/workflows/build-mcl-core.yml`；宿主调试流程见 `DEBUGGING.md`。

## 开始前

- 先阅读目标目录内更具体的说明：`Mcl.Core/Dotnetdetour/AGENTS.md`、`Mcl.Core/Dotnetdetour/UI/AGENTS.md`、`Mcl.Core/Tools/AGENTS.md`、`tests/AGENTS.md`。子目录规则优先于本文件。
- 本地 `REFACTOR_PLAN.md` 仅供个人参考，已被 `.gitignore` 忽略，不纳入仓库。
- 先检查 Git 状态，保留用户已有修改；禁止使用 reset/clean 或批量还原来消除工作区差异。
- `Dotnetdetour/Initialize.cs` 含模块初始化器（`HookBootstrapper.InitializeOnLoad`），加载生产 DLL 即可能安装 Hook、创建控制台和启动后台服务。不要为单元测试或工具反射加载生产 DLL。
- 游戏进程 Hook 只负责启动参数、输出和进程生命周期；不要重新加入外部调试器附加、进程隐藏或驱动控制逻辑。

## 目录与边界

- 当前重构范围是 `Mcl.Core/Dotnetdetour`、`Mcl.Core/Tools`；`Extensions`、`NeteaseProtocol`、`Network`、`Utils`、`Properties` 只做必要的调用同步和反编译注释清理。
- `Mcl.Core.csproj` 设置了 `EnableDefaultItems=False`：`Dotnetdetour/**`、`Tools/**` 使用 `Compile`/`Page` 通配符，其他目录必须显式列项；在这些目录新增文件时要同步修改 csproj。
- 外部启动器类型、混淆后的类型/方法/字段名、Hook 特性内字符串、协议字段和旧配置键都是兼容契约，不能做普通文本式“全局改名”。适配新版启动器时只同步混淆名，不顺带改语义。
- 目录移动默认保留原公共命名空间（如 `Models.Entity`、`Mcl.Core.Updater`、`UI.Forms`、`UI.Injector`、`Mcl.Core.Tools`、`Net.Nekocurit.Cipher`）；命名空间整理应作为另一次明确的 API 迁移。

## 构建与验证

在仓库根目录的 PowerShell 中运行：

```powershell
.\scripts\Validate-Refactor.ps1
```

其他机器传入本机宿主目录：

```powershell
.\scripts\Validate-Refactor.ps1 -LauncherDirectory 'D:\Games\MCLauncher'
```

- 脚本先运行 `scripts/Verify-Source.ps1` 做源码审计，再以 x86 构建主项目；输出与日志在 `.artifacts/validation`，不会覆盖 `Mcl.Core/bin`、`obj`。
- 源码审计检查：
  - 无反编译元数据注释（Token/RVA/File Offset）；
  - 直接 `Console.Write*` 只出现在 `ConsoleOutput.cs`，以及 `GameProcessHooks.cs` 中受 `WpfConfig.ShowGameLogsInConsole` 保护的语句里；
  - 所有 XAML `Window`/`BaseWindow` 合并共享 `Fluent.xaml`，且不在窗口级重复定义 Style；
  - **XAML 窗口数恰为 24**，**`ConfigManager` 中 `new ConfigEntry(` 恰为 51**；
  - 不存在 `WpfConfig.Legacy.cs`。
- 新增/删除窗口或配置项时，必须同步更新 `Verify-Source.ps1` 中的计数和相关文档。
- 无宿主程序集时可用 `-SkipMainBuild` 只跑源码审计；这不等于主项目构建成功。
- 本地与 CI 统一引用实际宿主 `WPFLauncher.exe`（本地 `MCLauncherDebug/WPFLauncher.exe`，CI 为私有仓库 `launcher/WPFLauncher.exe`）。`WPFLauncher.dump*.exe` 仅供手动诊断，不作为默认构建引用。
- Rider 调试使用 **WPFLauncher Debug** 配置（`scripts/Prepare-LauncherDebug.ps1` 成对部署 DLL/PDB 到 `MCLauncherDebug`），细节见 `DEBUGGING.md`。
- 不运行真实登录、游戏、驱动或联网房间操作来验证外观或功能；需要这些验证时先向用户说明。

## 测试与诊断

- 不再维护 `Mcl.Core.SmokeTests` 或源码链接的宿主桩测试。
- 修改 Detour 后运行 `tests/Mcl.Core.DetourProbe`，普通运行与 Rider 调试都应输出 `Result=14`。
- `tests/RoomManage.RenderingTests.cjs` 只用 jsdom 检查 HTML 渲染与转义；依赖放在 `.artifacts`，不提交 `node_modules`。
- 诊断项目通过 `LauncherDirectory` 解析依赖，不加入生产项目、初始化器或启动器分发目录。

## 私有依赖与 C# 引用

- `WPFLauncher`、`WPFControls`、CefSharp、NLog、Newtonsoft.Json、websocket-sharp、3DTools 等编译依赖统一由私有仓库 `WPFLauncher_Hook_Build` 提供；宿主 EXE/DLL 和编译引用程序集不得复制进本仓库、Release 或 Actions artifact（`.gitignore` 已拦截 `WPFLauncher*`、`WPFControls.dll`、`CefSharp*.dll`）。
- 例外：`Mcl.Core/DLLs/Mono.Cecil.dll` 是已入库并作为 `EmbeddedResource` 编入的现有依赖；不要按此先例新增入库二进制。
- 新增托管 DLL/EXE 引用时，先把文件放入 `WPFLauncher_Hook_Build/launcher`，再在私有仓库运行 `scripts/Update-Dependencies.ps1`（校验文件类型、重建 `SHA256SUMS.txt`、提交并推送）；不要手工维护哈希或只上传二进制。
- 主项目只提交引用配置，使用 `$(LauncherDirectory)`，不写本机绝对路径；`Reference Include` 使用程序集简单名称：

```xml
<Reference Include="Example">
  <HintPath>$(LauncherDirectory)\Example.dll</HintPath>
  <Private>false</Private>
</Reference>
```

- 主宿主使用现有 `$(LauncherAssemblyPath)`；其他托管 EXE 与 DLL 一样通过 `$(LauncherDirectory)` 引用。
- 宿主已提供的程序集设 `<Private>false</Private>`。确需随插件分发时设 `true`，并显式增加公开产物复制步骤、确认授权；仅设 `Private=true` 不会让 Actions 发布它。经批准的独立运行时文件只能放入 `build-artifacts` 分支的 `build/`。
- 原生 DLL/EXE 不是 C# 引用：通过 P/Invoke 使用，按运行时资源单独处理（优先作为嵌入资源）。
- Actions 的 `WPFLAUNCHER_HOOK_BUILD_DEPLOY_KEY` 是只读 Deploy Key；不得打印密钥，不得让工作流上传 `.private-build` 内容。
- 可选 WebView2 后端（`WpfConfig.UseWebView2`，默认关闭、重启生效）的 `Microsoft.Web.WebView2.Core/Wpf`（1.0.4402.50）与 x86 `WebView2Loader.dll` 同样由私有仓库 `launcher/` 提供，但只作为 `EmbeddedResource` 编入 `Mcl.Core.dll`，不要添加编译期 `<Reference>`：CLR 会先探测启动器目录再触发 `AssemblyResolve`，外部同名 DLL 会覆盖嵌入副本。运行时按内容哈希解包到本地缓存并用 `Assembly.UnsafeLoadFrom` 先 Core 后 Wpf 加载，再通过 `WebView2Api` 反射调用；升级版本时同步 `WebView2Sdk.SdkVersion` 与 `THIRD-PARTY-NOTICES.md`。不要把这些二进制提交到本仓库或构建产物。启用时由 `Features/Browser` 以 DesignMode 方式跳过 CEF 初始化；默认路径仍走 CefSharp，Runtime 缺失或预检失败时自动保持默认路径。

## CI、构建产物与更新

- `Build Mcl.Core` 只在推送到 `main` 且改动 `Mcl.Core/**`、`scripts/**` 或工作流文件时触发；只更新私有仓库二进制不会触发。需要时手动运行：

```powershell
gh workflow run build-mcl-core.yml --repo daijunhaoMinecraft/WPFLauncher_Hook --ref main
```

- CI 先按 `SHA256SUMS.txt` 校验私有依赖，再构建 Release/x86，并把唯一公开产物 `build/Mcl.Core.dll` 发布到 orphan 分支 `build-artifacts`；`main` 不跟踪任何生成的 DLL，也不保留 `build/` 目录。
- 产物提交继承源码提交消息并附带 `MCL-SOURCE-COMMIT: <sha>`；更新窗口应显示源码提交内容并链接到源码提交。
- `concurrency` 取消旧运行；发布前与推送前都必须确认 `GITHUB_SHA` 仍是 `origin/main`，旧运行不得覆盖新产物。
- `HookUpdateManager.BuildRef` 必须为 `build-artifacts`，`BuildFilePath` 必须为 `build/Mcl.Core.dll`；下载地址固定到具体产物提交，避免 Raw/CDN 缓存。
- `wintun.dll`（`Resources/Native`）与 4399 验证码模板（`Resources/Captcha/templates.json`）是经批准的嵌入资源；不再单独分发 `wintun.dll`、`ocr.dll`、`OcrProxy.dll`、`WmCode.dll`。模板只能由 `scripts/Generate-CaptchaTemplates.ps1` 从上游 `templates.h` 重新生成，不要手改 JSON。
- 第三方组件许可变化时同步 `THIRD-PARTY-NOTICES.md`。

## 改码原则

- 先提取重复实现，再改调用；不要在同一次改动中同时改变业务语义和文件位置。
- 用 Rider 的符号/调用层级工具确认影响；工具不支持某个符号时再回退到源码搜索。
- 保留解释协议约束和线程模型的注释；删除 Token/RID/RVA/File Offset、无用的教程提示和整段旧代码注释。
- 新窗口接入共享 Fluent 主题；新配置在 `WpfConfig` 定义字段并在 `ConfigManager.Registry` 注册（规则见 `Dotnetdetour/AGENTS.md`）；两者都要更新审计计数与文档。
- 日志与凭据：诊断信息用 Debug 级别，不全局替换 `Console.Out`，不输出密码、Cookie、Sauth 等凭据。

## 完成后报告

- 记录改动范围、构建结果（是否跳过主构建）、测试/诊断结果，以及未验证的宿主行为。
- 不要把“XAML 能编译”或“源码审计通过”描述成完整功能验证；界面外观与宿主集成需在真实宿主中人工验证。
