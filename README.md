# MCLauncher Hook

<p align="center">
  <img src="assets/未标题-5.png" width="700" alt="MCLauncher Hook 插件与网易我的世界启动器">
</p>
<p align="center">更好的网易我的世界启动器</p>
<p align="center">
  <a href="#下载方式"><strong>下载</strong></a> ·
  <a href="#功能">功能图解</a> ·
  <a href="#安装">安装教程</a> ·
  <a href="#构建方式">构建步骤</a> ·
  <a href="https://wpfhook.theconsole.top/">API 文档</a> ·
  <a href="#反馈与支持">反馈与支持</a>
</p>

MCLauncher Hook 是网易《我的世界》Windows 启动器的插件。在启动器内即可切换账号、邀请好友、管理房间和云存档，也可以为 Java 版和基岩版分别设置启动选项。

## 下载方式

| 使用场景 | 下载 | 接下来怎么做 |
| --- | --- | --- |
| 首次安装 | [下载站 · 完整安装器](https://openlist.theconsole.top/openlist/share/WPFLauncher_Hook/Installer) | 选择文件名带有 `WithWPFHook` 和插件版本号的 EXE，按[完整安装](#完整安装)操作 |
| 已有启动器 | [稳定版 Mcl.Core.dll](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest/download/Mcl.Core.dll) · [发布说明](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest) | 日常使用推荐。先备份，再[手动替换插件](#手动安装) |
| 体验新功能 | [开发版 Mcl.Core.dll](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/raw/build-artifacts/build/Mcl.Core.dll) · [构建记录](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/actions/workflows/build-mcl-core.yml) | 由 GitHub Actions 更新，可能领先于稳定版，也可能不稳定 |

> 从 **7.0.3** 起，更新插件只需替换 **`Mcl.Core.dll`**。组网所需的 Wintun 和 4399 验证码模板均已内嵌，无需再下载 `wintun.dll`、`ocr.dll`、`OcrProxy.dll` 或 `WmCode.dll`。

## 功能

[启动与设置](#启动与设置) · [账号与好友](#账号与好友) · [联机大厅](#联机大厅) · [本地联机](#本地联机) · [游戏启动](#游戏启动) · [日志与诊断](#日志与诊断) · [网页与接口](#网页与接口) · [下载与更新](#下载与更新)

截图来自多个版本，按钮位置可能有所变化。找不到同名选项时，打开启动器的 **设置 → MCL 扩展设置**，用顶部搜索框按名称、说明或配置字段名查找。

### 启动与设置

在支持的版本上**直接运行** `WPFLauncher.exe`，即可进入网易启动器的登录流程，无需先打开发烧平台。

<p align="center">
  <img src="assets/image-20260220180154495.png" width="700" alt="直接启动后显示的网易我的世界登录窗口"><br>
  <sub>直接启动后显示的网易我的世界登录窗口</sub>
</p>

**第一次启动时**，在「MCL 设置」中选择分类，调整选项后点击「保存并应用」。登录后也能从启动器内的「MCL 扩展设置」修改配置。

<p align="center">
  <img src="image/Release/7.0.0-DLL-Public/PixPin_2026-09-12_15-40-42.png" width="760" alt="启动器设置左侧的“MCL 扩展设置”入口和右侧分类面板"><br>
  <sub>启动器设置左侧的“MCL 扩展设置”入口和右侧分类面板</sub>
</p>

插件将设置保存在启动器目录的 `config.json`。再次启动时选「直接加载」沿用配置，选「进入设置」先修改再启动。

<p align="center">
  <img src="assets/image-20260220182247700.png" width="480" alt="检测到已有配置时的启动选择，旧版按钮为“不加载”和“加载”"><br>
  <sub>检测到已有配置时的启动选择，旧版按钮为“不加载”和“加载”</sub>
</p>

如需跳过启动选择，在 `WPFLauncher.exe` 同目录创建一个名为 `ApplyConfig` 的空文件，不带扩展名。已有 `config.json` 时，下次启动会自动加载。删除 `ApplyConfig` 即可恢复询问。

<details>
<summary>查看早期配置面板与启动器界面</summary>

<p align="center">
  <img src="assets/PixPin_2026-08-21_12-33-04.png" width="380" alt="旧版配置面板，相关选项现已按功能分类"><br>
  <sub>旧版配置面板，相关选项现已按功能分类</sub>
</p>

**多开启动器**时，可以把不同的窗口放到两台显示器上。多开时，更新程序会避免多个实例同时执行更新。

<p align="center">
  <img src="image/Release/3.0.3-MultiOpen/1.png" width="760" alt="3.0.3 版本的双屏多开示例"><br>
  <sub>3.0.3 版本的双屏多开示例</sub>
</p>

早期版本的**禁用活动广告**功能针对下图这类活动弹窗。

<p align="center">
  <img src="assets/image-20260220190722427.png" width="580" alt="旧版启动器的活动广告窗口"><br>
  <sub>旧版启动器的活动广告窗口</sub>
</p>

旧版还展示过窗口检测、设备信息和随机 MAC 地址相关的诊断日志。分享此类日志前，请先移除账号与设备信息。

</details>

### 账号与好友

在「账号与存档」选择使用**账号管理器**登录。在账号列表中可添加、编辑、删除账号，也可以选择「手动输入（一次性）」或「使用原版登录」。

<p align="center">
  <img src="assets/PixPin_2026-08-21_12-10-27.png" width="580" alt="账号管理器中的登录、添加、编辑和删除操作"><br>
  <sub>账号管理器中的登录、添加、编辑和删除操作</sub>
</p>

**添加账号**时可选 4399、手机号、网易邮箱、Cookie（Sauth）和网易大神扫码登录。使用扫码时，选择「扫码登录 → 开始扫码登录」，用网易大神 App 扫码并确认，成功后点击「保存」。

<p align="center">
  <img src="assets/PixPin_2026-08-21_12-10-40.png" width="390" alt="添加账号时填写名称、选择类型和备注，旧版截图尚无扫码选项"><br>
  <sub>添加账号时填写名称、选择类型和备注，旧版截图尚无扫码选项</sub>
</p>

**切换账号前**，先保存进度并退出联机房间。在启动器内打开「MCL 扩展设置 → 账号」，选中账号后点击「切换到此账号」或双击该账号。启动器会先注销当前账号并关闭窗口，随后用所选账号重新登录。

**查找好友**时，在添加好友窗口输入昵称或 UserID，核对头像和签名后即可发送好友申请。好友列表支持手动刷新在线状态。

<p align="center">
  <img src="image/Release/7.0.2-DLL-Public/PixPin_2026-12-02_19-56-09.png" width="760" alt="在添加好友窗口搜索玩家并查看账号详情"><br>
  <sub>在添加好友窗口搜索玩家并查看账号详情</sub>
</p>

### 联机大厅

**创建房间**时，选择地图，填写房间名称，设置可见性和人数上限。设置密码时可以使用字母和中文。

<p align="center">
  <img src="assets/image-20260220185947702.png" width="620" alt="创建房间时填写名称、密码并调整人数上限"><br>
  <sub>创建房间时填写名称、密码并调整人数上限</sub>
</p>

进入房间后，默认打开 **MCL 房间管理窗口**。上方显示房间号、人数、房主和游戏状态。下方可以开始或进入游戏、邀请好友、备份存档或举报房间。**关闭这个窗口会退出房间。**

<p align="center">
  <img src="image/Release/7.0.1-DLL-Public/PixPin_2026-10-17_11-38-10.png" width="760" alt="MCL 房间管理窗口中的房间状态、常用操作和分享按钮"><br>
  <sub>MCL 房间管理窗口中的房间状态、常用操作和分享按钮</sub>
</p>

- **分享房间**可选择「复制房间链接」或「复制房间信息（含密码）」。发到公开群聊前，先检查内容是否包含房间密码。
- **修改设置**时，房主可以调整可见性、允许保存存档、设置新密码或取消密码保护。修改密码只影响之后加入的玩家。
- **管理成员**时，房主可以踢出玩家、转移房主。先在「联机与房间」开启「启用房间黑名单」，再按 UserID 或匹配玩家名称的正则表达式添加规则。当前匹配的玩家会被移出房间。

如需使用**原版房间窗口**，在「联机与房间」关闭「用 MCL 房间管理窗口替换启动器自带房间管理」。

<p align="center">
  <img src="assets/image-20260220181140851.png" width="680" alt="原版房间窗口与控制台中的房间状态"><br>
  <sub>原版房间窗口与控制台中的房间状态</sub>
</p>

要在**浏览器中管理房间**，先按[网页与接口](#网页与接口)开启 Web 服务器。加入房间后打开 `/roommanage`，检查页面顶端的 WebSocket 地址并点击「连接」，即可查看成员和管理黑名单。

<p align="center">
  <img src="assets/image-20260220181624097.png" width="720" alt="Web 房间管理器中的房间信息、玩家列表和黑名单入口"><br>
  <sub>Web 房间管理器中的房间信息、玩家列表和黑名单入口</sub>
</p>

在「账号与存档」开启「更高级的存档管理界面」，即可使用**多槽位云存档**。选择「新建备份」可保留当前进度。载入前请确认槽位、保存时间和存档大小，覆盖或删除前请先备份。

<p align="center">
  <img src="image/Release/6.0.0-DLL-Public/PixPin_2026-08-23_21-19-34.png" width="720" alt="多槽位云存档管理窗口中的重命名、删除和载入操作"><br>
  <sub>多槽位云存档管理窗口中的重命名、删除和载入操作</sub>
</p>

有保存权限时，退出房间前留意存档提示。想保留本次进度，请先确认保存。

<p align="center">
  <img src="assets/image-20260220182611828.png" width="480" alt="离开房间时确认是否将存档保存到云端"><br>
  <sub>离开房间时确认是否将存档保存到云端</sub>
</p>

需要**自定义服务器地址**时，在「联机与房间」启用「自定义IP进入服务器」。出现「更改房间 IP」窗口后，填入目标 IP 和端口，点击「应用」。

<p align="center">
  <img src="image/Release/3.0.5-DLL-Public/2.png" width="700" alt="启动时修改房间 IP 和端口的窗口"><br>
  <sub>启动时修改房间 IP 和端口的窗口</sub>
</p>

### 本地联机

使用**端口转发**前，先启动自己的游戏服务器，在「联机与房间」开启「允许内网穿透」。房主选择启用端口转发后，在「TCP 转发配置」填写目标 IP 和游戏服务器端口。加入方按提示设置端口。

<p align="center">
  <img src="image/Release/3.0.9-DLL-Public/1.png" width="760" alt="本地联机转发示例，左侧为游戏画面，右侧为房间和服务器"><br>
  <sub>本地联机转发示例，左侧为游戏画面，右侧为房间和服务器</sub>
</p>

- **组网模式**需要同时开启「允许内网穿透」和「使用组网模式」。选择组网后按窗口提示分配虚拟 IP。
- **过滤玩家名称**时，在「联机与房间」中填写多个关键字，用英文分号隔开。

**本地联机云存档**默认开启。房主可从本地联机页面右侧上传、下载或管理云存档。下载会覆盖当前本地存档。正常退出游戏后可确认上传，也可选择「以后自动上传」。此选项与联机大厅的多槽位存档独立。

<p align="center">
  <img src="image/Release/7.0.1-DLL-Public/PixPin_2026-10-17_11-37-43.png" width="720" alt="启动器自带的云存档管理窗口，可查看存档大小和上传时间"><br>
  <sub>启动器自带的云存档管理窗口，可查看存档大小和上传时间</sub>
</p>

### 游戏启动

#### Java 版

在「Java 版」中填写自定义 JVM 参数，选择 `java.exe` 或 `javaw.exe`，并分别设置是否保留 `resourcepacks`、`shaderpacks` 和 `config` 目录。默认沿用启动器选择的游戏目录。开启「强制使用 .minecraft 文件夹」后，使用下载目录下的 `Game\.minecraft`。

要加载本地模组，点击「打开注入目录」，将与当前游戏及加载器版本匹配的 `.jar` 放入 `ModsInject`，勾选「启用模组注入」并保存。下次启动 Java 游戏时生效。

<p align="center">
  <img src="image/Release/4.1.2-DLL-Public/PixPin_2026-08-05_13-42-58.png" width="720" alt="Java 版 ModsInject 目录与游戏中的模组加载示例"><br>
  <sub>Java 版 ModsInject 目录与游戏中的模组加载示例</sub>
</p>

#### 基岩版

在「基岩版」开启「自由选择基岩版客户端」。选择包含各版本子目录的上级目录，例如 `MinecraftBENetease`。每个版本子目录下都应有 `Minecraft.Windows.exe`。启动时从「可用版本」中选择本次要使用的客户端。

<p align="center">
  <img src="assets/image-20260220183145651.png" width="520" alt="基岩版路径选择窗口中的根目录与可用版本"><br>
  <sub>基岩版路径选择窗口中的根目录与可用版本</sub>
</p>

在**基岩版缓存**中可以设置 PackCache 清理名单、MCP 资源来源和持续时间。热清理和热复制默认关闭。清理会删除匹配的文件或整个子目录，复制可能覆盖同名文件，请先备份。

<p align="center">
  <img src="image/Release/7.0.0-DLL-Public-Fix/PixPin_2026-10-10_20-45-32.png" width="710" alt="基岩版缓存分类中的清理、复制和目录选项"><br>
  <sub>基岩版缓存分类中的清理、复制和目录选项</sub>
</p>

#### 启动前内存优化

在「常规」中开启「游戏启动前进行内存优化」。下面是一次运行前后的任务管理器截图，实际占用会随机器和进程状态变化。

<p align="center">
  <img src="assets/MemoryOptimize.png" width="680" alt="任务管理器中的内存占用对比，左侧为优化前，右侧为优化后"><br>
  <sub>任务管理器中的内存占用对比，左侧为优化前，右侧为优化后</sub>
</p>

### 日志与诊断

控制台显示启动状态、更新信息和日志。需要排查问题时，在「日志与诊断」开启「启用详细日志」。保存后立即生效，也可选择将启动器日志写入 `logs` 目录。

<p align="center">
  <img src="assets/image-20260220174956351.png" width="700" alt="控制台中的启动器版本、插件标识与日志输出"><br>
  <sub>控制台中的启动器版本、插件标识与日志输出</sub>
</p>

**控制台模式**在下次启动时生效。若只想关闭日志窗口并继续使用启动器，选择「通道控制台」。

| 模式 | 配置值 | 关闭窗口的效果 |
| --- | --- | --- |
| 默认控制台 | `AllocConsole` | 会结束启动器 |
| 通道控制台 | `Pipe` | 启动器继续运行，该窗口停止接收后续日志 |
| 关闭 | `Off` | 不创建控制台窗口 |

<p align="center">
  <img src="image/Release/7.0.3-DLL-Public/console.png" width="700" alt="在 Web 设置的“日志与诊断”中选择通道控制台，离线示例"><br>
  <sub>在 Web 设置的“日志与诊断”中选择通道控制台，离线示例</sub>
</p>

启动器目录下无扩展名的 `DisableConsole` 文件优先于上述设置。想恢复控制台时，移除该文件，检查「控制台模式」并重启。

**游戏日志**可以独立显示在控制台或 WPF 日志窗口中。在启动游戏前开启对应选项，运行后可在独立窗口中查看和导出日志。

<p align="center">
  <img src="image/Release/7.0.0-DLL-Public/PixPin_2026-09-12_15-41-35.png" width="700" alt="游戏运行日志窗口与导出按钮"><br>
  <sub>游戏运行日志窗口与导出按钮</sub>
</p>

分享截图或日志前请遮盖账号、密码、Cookie、Sauth 和设备标识。平时建议关闭「记录账号敏感诊断」。

### 网页与接口

#### 实验性 WebView2

默认使用 CefSharp。在「常规」勾选「使用 WebView2 浏览器内核」，保存后重启。未安装 Microsoft Edge WebView2 Runtime 时会回退到 CefSharp。启用后支持右键菜单和 F12 开发者工具，原有网络抓包功能不可用，4399 登录辅助请求与网页不共享 Cookie。

<p align="center">
  <img src="image/Release/7.0.3-DLL-Public/webview.png" width="700" alt="在 Web 设置的“常规”分类中启用 WebView2，离线示例"><br>
  <sub>在 Web 设置的“常规”分类中启用 WebView2，离线示例</sub>
</p>

#### HTTP 与 WebSocket

在「下载与服务」开启「启用Web服务器」，确认端口后保存。服务默认关闭，端口默认为 `4600`。服务使用通配地址监听，请限制访问范围，不要直接暴露到公网。

| 本机地址 | 用途 |
| --- | --- |
| `http://127.0.0.1:4600/` | 检查服务状态和接口列表 |
| `http://127.0.0.1:4600/settings` | 在浏览器中查看、搜索和保存配置 |
| `http://127.0.0.1:4600/roommanage` | 查看当前联机房间和成员 |
| `ws://127.0.0.1:4600/websocket` | 接收实时事件，消息示例见 [WebSocket.html](WebSocket.html) |

如果更改了端口，将上表中的 `4600` 换成实际值。在浏览器中打开根地址，可先检查服务是否返回接口列表。

<p align="center">
  <img src="assets/image-20260220184935472.png" width="650" alt="HTTP 服务根地址返回的 JSON 和接口列表"><br>
  <sub>HTTP 服务根地址返回的 JSON 和接口列表</sub>
</p>

连接 WebSocket 后，消息区会按接收顺序显示事件。

<p align="center">
  <img src="image/Release/3.0.4-DLL/1.png" width="680" alt="WebSocket 测试页的连接状态和事件记录"><br>
  <sub>WebSocket 测试页的连接状态和事件记录</sub>
</p>

开发者可在 [API 文档](https://wpfhook.theconsole.top/) 查询接口。`GET /StartNetGame` 用于启动网络游戏，`entity_id` 指定游戏，`role_index` 指定角色序号，`0` 代表第一个角色。

<p align="center">
  <img src="assets/image-20260220184744452.png" width="680" alt="API 文档的分类导航与接口说明"><br>
  <sub>API 文档的分类导航与接口说明</sub>
</p>

### 下载与更新

「下载与服务」支持多线程下载。启用后默认使用 8 个线程，文件大小阈值默认为 30 MiB，两项均可调整。小于阈值的文件仍用单线程下载。

「更新」中可以分别控制启动器更新检查与 `Mcl.Core.dll` 自更新。插件渠道有 **Release 版**和 **Build 版**。前者跟随 GitHub 正式发布，后者跟随 `build-artifacts` 分支的最新成功构建。

<p align="center">
  <img src="image/Release/7.0.1-DLL-Public/PixPin_2026-10-17_11-46-11.png" width="680" alt="启动器更新窗口中的当前版本、最新版本和更新内容"><br>
  <sub>启动器更新窗口中的当前版本、最新版本和更新内容</sub>
</p>

## 安装

需要 Windows、[.NET Framework 4.8 运行时](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48) 和兼容的 x86 版 `WPFLauncher.exe`。以下两种方式任选一种。`7.0.3-DLL-Public` 完整安装器搭配的启动器版本为 `1.15.37.26894`。

### 完整安装

1. 打开[下载站的 Installer 目录](https://openlist.theconsole.top/openlist/share/WPFLauncher_Hook/Installer)，下载与[最新 Release](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest) 对应的安装器。例如 `MCLauncher_1.15.37.26894_WithWPFHook_7.0.3-DLL-Public.exe`。
2. 在安装包所在文件夹打开 PowerShell，可用下面的命令计算校验值，与对应 Release 的「下载校验」核对。

```powershell
# 以 7.0.3 为例，其他版本请换成实际文件名
Get-FileHash -Algorithm SHA256 -LiteralPath '.\MCLauncher_1.15.37.26894_WithWPFHook_7.0.3-DLL-Public.exe'
```

3. 如果已有启动器，先完全退出，并备份原来的 `Mcl.Core.dll` 和 `config.json`。
4. 运行安装器，按向导确认安装位置和快捷方式。安装包已包含启动器和插件，安装完成后直接进入[首次启动](#首次启动)。

### 手动安装

#### 第一步　找到启动器目录

右键桌面的网易《我的世界》启动器快捷方式，选择「打开文件所在的位置」。确认目录中有 `WPFLauncher.exe` 和 `Mcl.Core.dll`。如果打开的是发烧平台的目录，请先找到实际的 `MCLauncher` 目录。

<p align="center">
  <img src="assets/7.png" width="540" alt="右键启动器快捷方式，选择“打开文件所在的位置”"><br>
  <sub>右键启动器快捷方式，选择“打开文件所在的位置”</sub>
</p>

<details>
<summary>还没有 WPFLauncher.exe？展开查看旧版网易启动器下载和安装图解</summary>

以下是旧版网易安装程序的操作记录，图中按钮和版本号可能与当前官网不同。若下载入口只提供发烧平台，使用上面的[完整安装](#完整安装)即可。已经有兼容启动器的用户可以跳过这部分。

可从[网易 Windows 下载页](https://adl.netease.com/d/g/mc/c/pe?type=windows)获取安装包。下图是早期官网的下载入口。

<p align="center">
  <img src="assets/1.png" width="630" alt="旧版网易官网中的 Windows 下载入口，当前页面可能已变化"><br>
  <sub>旧版网易官网中的 Windows 下载入口，当前页面可能已变化</sub>
</p>

确认保存位置后点击「开始下载」。浏览器自带的下载窗口也可以完成这一步。

<p align="center">
  <img src="assets/2.png" width="470" alt="下载管理器中确认安装文件保存位置"><br>
  <sub>下载管理器中确认安装文件保存位置</sub>
</p>

下载完成后打开安装程序。

<p align="center">
  <img src="assets/3.png" width="470" alt="下载完成后点击“打开”"><br>
  <sub>下载完成后点击“打开”</sub>
</p>

阅读并同意协议后选择「快速安装」。若需要指定目录，选择「自定义安装」，记下安装路径。

<p align="center">
  <img src="assets/4.png" width="380" alt="网易旧版安装向导中的协议、快速安装与自定义安装入口"><br>
  <sub>网易旧版安装向导中的协议、快速安装与自定义安装入口</sub>
</p>

选择「立即体验」，检查启动器能否打开。

<p align="center">
  <img src="assets/5.png" width="380" alt="网易旧版安装程序的完成页面"><br>
  <sub>网易旧版安装程序的完成页面</sub>
</p>

如果看到迁移提示，关闭提示窗口。按第一步找到安装目录，再继续下面的操作。

<p align="center">
  <img src="assets/6.png" width="440" alt="旧版启动器迁移提示右上角的关闭按钮"><br>
  <sub>旧版启动器迁移提示右上角的关闭按钮</sub>
</p>

</details>

#### 第二步　检查宿主版本并退出

对照所选 Release 的适配说明。如果需要更新宿主，先完成更新，再关闭启动器和更新器。已有兼容版本可以直接进入第三步。

<details>
<summary>展开查看使用 Updater 更新旧版启动器的四步图解</summary>

1. 在 `MCLauncher` 安装目录打开 `Updater` 文件夹。

<p align="center">
  <img src="assets/8.png" width="660" alt="在启动器安装目录中定位 Updater 文件夹"><br>
  <sub>在启动器安装目录中定位 Updater 文件夹</sub>
</p>

2. 双击运行 `MCLauncherUpdater.exe`。

<p align="center">
  <img src="assets/9.png" width="660" alt="Updater 目录中的 MCLauncherUpdater.exe"><br>
  <sub>Updater 目录中的 MCLauncherUpdater.exe</sub>
</p>

3. 核对当前版本与最新版本，确认兼容后点击「立即更新」。

<p align="center">
  <img src="assets/10.png" width="370" alt="更新程序中的版本信息与“立即更新”按钮"><br>
  <sub>更新程序中的版本信息与“立即更新”按钮</sub>
</p>

4. 更新完成后点击「确定」。若启动器自动打开，请先将它完全退出。

<p align="center">
  <img src="assets/11.png" width="380" alt="更新完成后的确认窗口"><br>
  <sub>更新完成后的确认窗口</sub>
</p>

</details>

#### 第三步　备份和替换插件

把原版 `Mcl.Core.dll` 复制到安装目录以外的位置。下载[稳定版插件](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest/download/Mcl.Core.dll)，将新文件复制到 `WPFLauncher.exe` 所在目录，确认替换同名文件。检查最终文件名确实为 `Mcl.Core.dll`，避免浏览器自动添加 `(1)`。

<p align="center">
  <img src="assets/12.png" width="720" alt="将 Mcl.Core.dll 放在图中选中的 WPFLauncher.exe 同一目录"><br>
  <sub>将 Mcl.Core.dll 放在图中选中的 WPFLauncher.exe 同一目录</sub>
</p>

### 首次启动

1. 双击 `WPFLauncher.exe`。首次出现「MCL 设置」时，可以保留默认值，点击「保存并应用」继续。
2. 打开启动器设置，检查左侧是否有「MCL 扩展设置」。已有配置时可以直接加载，设置入口仍然可用。
3. 如需切换账号、选择客户端或调整日志，按[功能图解](#功能)操作。

<p align="center">
  <img src="image/Release/7.0.0-DLL-Public/PixPin_2026-09-12_15-38-26.png" width="710" alt="首次启动时的 MCL 设置窗口，右下角为“保存并应用”"><br>
  <sub>首次启动时的 MCL 设置窗口，右下角为“保存并应用”</sub>
</p>

### 更新与回退

| 遇到的情况 | 处理办法 |
| --- | --- |
| Windows 提示文件正在使用 | 退出所有启动器实例和更新器，确认 `WPFLauncher.exe` 已结束后再替换 |
| 找不到扩展设置 | 核对快捷方式的目标、DLL 所在目录和文件名，再核对宿主与插件版本 |
| 更新后无法启动 | 完全退出，恢复备份的同名 DLL。如果同时升级了宿主，请使用与该宿主匹配的插件 |
| 想恢复原版 | 手动安装的用户可退出后还原安装前备份的原版 DLL。没有原版备份时，用对应版本的官方安装程序修复 |

## 构建方式

项目是面向 **.NET Framework 4.8 / x86** 的 WPF 类库，使用 WinForms 组件。构建目标是 `Mcl.Core.dll`。只想使用插件的玩家可以直接按[安装](#安装)一节操作。

### 1. 准备开发环境

在 Windows 上安装 [Git](https://git-scm.com/)、PowerShell 7、[.NET SDK](https://dotnet.microsoft.com/zh-cn/download/dotnet/10.0) 和 [.NET Framework 4.8 开发人员工具包](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48)。CI 使用 .NET SDK 10.0.x。仅装运行时会缺少编译需要的引用程序集。[Rider](https://www.jetbrains.com/zh-cn/rider/) 可选。

打开 PowerShell，克隆仓库并进入根目录。以下命令都从这个目录运行。

```powershell
git clone https://github.com/daijunhaoMinecraft/WPFLauncher_Hook.git
Set-Location .\WPFLauncher_Hook
dotnet --list-sdks
```

**暂时没有宿主依赖**时，可以先检查源码、XAML 和配置注册表。此命令跳过主项目构建，不生成 DLL。

```powershell
.\scripts\Validate-Refactor.ps1 -SkipMainBuild
```

### 2. 准备宿主依赖

公开仓库不包含网易启动器和私有编译依赖。维护者可使用 `WPFLauncher_Hook_Build` 私有仓库的 `launcher` 目录。自行构建时，请准备有权使用、版本匹配的 x86 宿主和引用程序集。仅从公开仓库克隆源码无法完成主项目构建。

| 文件 | 要求 |
| --- | --- |
| `WPFLauncher.exe` | 需要可供编译器读取 .NET 元数据的实际宿主。普通安装包中的 EXE 可能无法直接用作引用 |
| `WPFControls.dll`、`3DTools.dll`、`CefSharp.dll`、`CefSharp.Core.dll`、`CefSharp.Wpf.dll` | 与宿主匹配的界面及浏览器组件 |
| `Newtonsoft.Json.dll`、`NLog.dll`、`websocket-sharp.dll` | 与宿主匹配的基础库 |
| `Microsoft.Web.WebView2.Core.dll`、`Microsoft.Web.WebView2.Wpf.dll`、x86 `WebView2Loader.dll` | SDK 版本 `1.0.4402.50`。这三个文件作为资源嵌入，运行时关闭 WebView2 也需要它们来完成构建 |

默认目录是仓库根目录下的 `MCLauncherDebug`。如果依赖已放在其他位置，在下一步传入 `-LauncherDirectory` 即可。项目已在 [Mcl.Core.csproj](Mcl.Core/Mcl.Core.csproj) 中定义引用路径，仓库也已包含 `Mono.Cecil.dll`、Wintun 和验证码模板。

**使用 Rider 时**，打开 [Mcl.Core.sln](Mcl.Core.sln)，在解决方案窗口展开 `Mcl.Core`。

<p align="center">
  <img src="assets/image-20260320192704888.png" width="760" alt="Rider 打开解决方案后，左侧显示 Mcl.Core 项目树"><br>
  <sub>Rider 打开解决方案后，左侧显示 Mcl.Core 项目树</sub>
</p>

展开「依赖项 → .NET Framework 4.8 → 程序集」检查引用。若有缺失，先对照上表检查文件名和目录。通过命令行指定的目录只作用于该次构建，Rider 默认读取 `MCLauncherDebug`。

<p align="center">
  <img src="assets/image-20260320192741186.png" width="340" alt="Rider 中的 .NET Framework 4.8 程序集列表"><br>
  <sub>Rider 中的 .NET Framework 4.8 程序集列表</sub>
</p>

<details>
<summary>对照旧版 Rider 教程查看引用来源</summary>

旧版截图中的「引用…」和「添加自…」可以帮助定位程序集。当前项目用 MSBuild 属性统一配置路径，查看后关闭对话框即可。保留项目里的原引用，避免把本机绝对路径写入项目文件。

<p align="center">
  <img src="assets/image-20260320192913935.png" width="460" alt="在“程序集”的右键菜单中找到“引用…”"><br>
  <sub>在“程序集”的右键菜单中找到“引用…”</sub>
</p>

<p align="center">
  <img src="assets/image-20260320193518887.png" width="350" alt="在添加引用窗口中找到文件选择入口"><br>
  <sub>在添加引用窗口中找到文件选择入口</sub>
</p>

<p align="center">
  <img src="assets/image-20260320193540552.png" width="660" alt="在文件选择框中核对宿主目录和 DLL 文件名"><br>
  <sub>在文件选择框中核对宿主目录和 DLL 文件名</sub>
</p>

</details>

### 3. 审计并构建 x86 插件

根据依赖所在位置选择一条命令。自定义目录请替换为本机的实际路径。

```powershell
# 使用仓库中的 MCLauncherDebug
.\scripts\Validate-Refactor.ps1

# 或使用单独准备的依赖目录
.\scripts\Validate-Refactor.ps1 -LauncherDirectory 'D:\Games\MCLauncher'
```

如果宿主 EXE 与依赖 DLL 分开存放，可在同一条命令中追加 `-LauncherAssemblyPath 'D:\Host\WPFLauncher.exe'`。

脚本先执行 [Verify-Source.ps1](scripts/Verify-Source.ps1)，再构建主项目。确认日志末尾为 **0 个错误**，并检查以下文件。

| 位置 | 内容 |
| --- | --- |
| `.artifacts\validation\main\bin\Mcl.Core.dll` | 本地验证构建的插件 |
| `.artifacts\validation\main-build.log` | 构建日志，可搜索 `error`、`MSB3245` 或缺失的文件名 |
| `.artifacts\validation\main\obj\` | 构建中间文件 |

### 4. 生成 Release 版本

需要发布配置时，先完成上一步，再按 [GitHub Actions 工作流](.github/workflows/build-mcl-core.yml) 的方式单独生成 Release/x86。下面使用默认依赖目录。若使用外部依赖，请将第一行的路径替换为上一步的目录。

```powershell
$launcher = (Resolve-Path -LiteralPath '.\MCLauncherDebug').Path
$output = Join-Path $PWD '.artifacts\release\bin'
$intermediate = Join-Path $PWD '.artifacts\release\obj'

dotnet build .\Mcl.Core\Mcl.Core.csproj -c Release -p:Platform=x86 `
    "-p:LauncherDirectory=$launcher" `
    "-p:OutputPath=$output\" `
    "-p:BaseIntermediateOutputPath=$intermediate\"

if ($LASTEXITCODE -ne 0) { throw 'Release 构建失败' }
Get-FileHash -LiteralPath (Join-Path $output 'Mcl.Core.dll') -Algorithm SHA256
```

取出 `.artifacts\release\bin\Mcl.Core.dll` 即可。只分发这个插件文件，保留宿主 EXE、编译引用和调试文件在本机。安装前按[手动安装](#手动安装)备份原文件。

### 5. 验证与调试

- **源码审计**检查源码约定、窗口主题和配置项数量。**主项目构建**进一步验证引用、C# 和 XAML 能否编译。界面外观与宿主集成需要单独验证。
- **调试插件**时，入口是完整的 x86 `WPFLauncher.exe`。请在独立的测试目录中配对使用同一次构建的 DLL 和 PDB。生产 DLL 含模块初始化器，加载时即可安装 Hook 和启动服务，请勿用反射加载它做测试。
- **独立诊断**可参考 [tests 说明](tests/AGENTS.md)。`Mcl.Core.DetourProbe` 正常运行应输出 `Result=14`。房间页面的渲染和转义可用 [RoomManage.RenderingTests.cjs](tests/RoomManage.RenderingTests.cjs) 离线检查。

更多约定见 [项目维护说明](AGENTS.md)。

## 反馈与支持

- [提交 Issue](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/issues) 时，请写明启动器版本、插件版本、复现步骤和预期结果。附上日志或截图前，请移除账号凭据与个人信息。
- [加入 QQ 群](https://qm.qq.com/q/3EiKyU7pDi) 讨论使用问题，也欢迎通过 [Pull Request](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/pulls) 提交改进。
- 本项目供学习交流，请勿用于非法用途或倒卖。源码许可见 [GPL-3.0](LICENSE)。4399 验证码识别移植自 [4399-captcha](https://github.com/guiwow1337/4399-captcha)，相关许可见[第三方组件声明](THIRD-PARTY-NOTICES.md)。

### 推荐项目

[FeverLauncherClient](https://github.com/daijunhaoMinecraft/FeverLauncherClient) 是一款第三方发烧平台客户端。

<p align="center">
  <a href="https://github.com/daijunhaoMinecraft/FeverLauncherClient"><img src="https://raw.githubusercontent.com/daijunhaoMinecraft/FeverLauncherClient/master/Image/README/draw_1.png" width="660" alt="FeverLauncherClient 客户端界面"></a>
</p>

<details>
<summary>项目维护时间表（2026 年 8 月至 9 月）</summary>

| 日期 | 维护记录 |
| --- | --- |
| 9 月 19 日 | 恢复维护，开学后更新频率降低 |
| 9 月 14 日 | 临时暂停维护至 9 月 19 日下午 |
| 9 月 6 日 | 恢复维护 |
| 8 月 27 日 | 暂停维护 |

</details>

### 赞助此项目

| 微信支付 | 支付宝 |
| :---: | :---: |
| <img src="image/sponsor/wechat.png" width="200" alt="微信收款码"> | <img src="image/sponsor/zhifubao.jpg" width="200" alt="支付宝收款码"> |

### Star History

[![项目 Star 历史曲线](https://api.star-history.com/chart?repos=daijunhaoMinecraft/WPFLauncher_Hook&type=date)](https://www.star-history.com/?repos=daijunhaoMinecraft%2FWPFLauncher_Hook&type=date)
