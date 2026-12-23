<p align="center">
  <img src="ico.png" width="80" alt="">
</p>
<h1 align="center">MCLauncher Hook</h1>
<p align="center">在网易《我的世界》Windows 启动器中切换账号、管理联机房间、调整游戏启动参数。</p>
<p align="center">
  <a href="https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest"><strong>最新版本与更新日志</strong></a> ·
  <a href="https://wpfhook.theconsole.top/">API 文档</a> ·
  <a href="https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/issues">问题反馈</a> ·
  <a href="https://qm.qq.com/q/3EiKyU7pDi">QQ 群</a>
</p>

## 下载与安装

适用于 Windows、[.NET Framework 4.8](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48) 和 x86 版 `WPFLauncher.exe`。

| 使用场景 | 下载 | 安装方法 |
| --- | --- | --- |
| 首次安装 | [完整安装器](https://openlist.theconsole.top/openlist/share/WPFLauncher_Hook/Installer) | 选择最新安装包，按提示安装启动器和插件 |
| 已有启动器 | [稳定版 Mcl.Core.dll](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest/download/Mcl.Core.dll) | 完全退出启动器，备份并替换 `WPFLauncher.exe` 同目录下的同名文件 |
| 体验开发版 | [最新构建](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/raw/build-artifacts/build/Mcl.Core.dll) | 替换方法同上。开发版可能不稳定，回退时先退出再还原备份 |

从 **7.0.3** 起，插件更新只需替换 `Mcl.Core.dll`。组网组件与 4399 验证码模板已内嵌，无需单独下载其他 DLL。

## MCL 扩展设置

启动 `WPFLauncher.exe`，在启动器设置中打开 **MCL 扩展设置**。

- **账号** · 用网易大神扫码添加账号。切换已保存的账号前，请先退出联机房间。
- **联机与房间** · 在 MCL 房间管理窗口邀请好友、管理黑名单或备份存档。关闭窗口会退出房间。
- **Java 版 / 基岩版** · 分别设置 JVM 参数和基岩版客户端。
- **更新** · 选择 Release 或 Build。插件与启动器分别检查更新。

<details>
<summary>控制台、启动配置与实验性 WebView2</summary>

- **日志与诊断 → 控制台模式** · 选「通道控制台」可单独关闭日志窗口，选「关闭」可停用控制台。更改后重启生效。关闭默认的 AllocConsole 窗口会结束启动器。
- **启动配置** · 在启动器目录创建无扩展名的空文件 `ApplyConfig`，下次启动会直接使用已有的 `config.json`。`DisableConsole` 文件优先于控制台设置。
- **常规 → 使用 WebView2 浏览器内核** · 默认使用 CefSharp，切换后需重启。缺少 WebView2 Runtime 时自动回退。WebView2 支持 F12，不支持原有网络抓包，4399 登录辅助请求与网页不共享 Cookie。

</details>

<details>
<summary>本地构建与调试</summary>

准备 .NET SDK（CI 使用 10.0.x）、.NET Framework 4.8 开发人员工具包及[项目引用](Mcl.Core/Mcl.Core.csproj)所需的宿主和 WebView2 SDK 文件。在仓库根目录运行 PowerShell。

```powershell
# 审计源码并构建 x86 插件，默认使用 MCLauncherDebug
.\scripts\Validate-Refactor.ps1 -LauncherDirectory 'D:\Games\MCLauncher'

# 没有宿主依赖时，仅审计源码
.\scripts\Validate-Refactor.ps1 -SkipMainBuild
```

输出位于 `.artifacts/validation`。请勿直接加载生产 DLL 进行测试，详见[维护约定](AGENTS.md)。

</details>

## 反馈与支持

[提交 Issue](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/issues) 时，请附启动器版本、插件版本和复现步骤，并从日志和截图中移除密码、Cookie 和 Sauth。

本项目供学习交流，请勿用于非法用途或倒卖。

[GPL-3.0](LICENSE) · [第三方组件](THIRD-PARTY-NOTICES.md) · [相关项目 FeverLauncherClient](https://github.com/daijunhaoMinecraft/FeverLauncherClient) · [微信赞助](image/sponsor/wechat.png) · [支付宝赞助](image/sponsor/zhifubao.jpg)
