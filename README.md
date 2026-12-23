<p align="center">
  <img src="ico.png" width="88" alt="MCLauncher Hook">
</p>

<h1 align="center">MCLauncher Hook</h1>

<p align="center">
  网易《我的世界》Windows 启动器插件 · 账号切换、房间管理与启动设置
</p>

<p align="center">
  <a href="https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest"><strong>下载稳定版</strong></a> ·
  <a href="https://openlist.theconsole.top/openlist/share/WPFLauncher_Hook/Installer">完整安装器</a> ·
  <a href="https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/tree/build-artifacts/build">开发构建</a> ·
  <a href="https://wpfhook.theconsole.top/">API 文档</a> ·
  <a href="https://qm.qq.com/q/3EiKyU7pDi">QQ 群</a>
</p>

## 安装

需要 Windows、[.NET Framework 4.8](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48) 和 x86 版 `WPFLauncher.exe`。

**首次安装**可直接使用[完整安装器](https://openlist.theconsole.top/openlist/share/WPFLauncher_Hook/Installer)，其中已包含启动器和插件。**已有启动器**只需替换一个文件。

1. 完全退出启动器，打开 `WPFLauncher.exe` 所在目录，备份原来的 `Mcl.Core.dll`。
2. 下载[稳定版 Mcl.Core.dll](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/releases/latest/download/Mcl.Core.dll)，覆盖同名文件。
3. 启动 `WPFLauncher.exe`，打开「MCL 扩展设置」。如需回退，退出启动器并还原备份。

从 **7.0.3** 起，组网组件和 4399 验证码模板已内嵌，无需另下 `wintun.dll`、`ocr.dll`、`OcrProxy.dll` 或 `WmCode.dll`。

## 常用设置

| 想做什么 | 在「MCL 扩展设置」中打开 |
| --- | --- |
| 切换已保存的账号 | **账号**，切换前先退出联机房间。添加账号时可用网易大神扫码登录 |
| 邀请好友、管理黑名单、备份存档 | **联机与房间** → 使用 MCL 房间管理窗口。关闭房间窗口会退出房间 |
| 调整游戏启动方式 | **Java 版** → 自定义 JVM 参数，或 **基岩版** → 自由选择基岩版客户端 |
| 关闭控制台或单独显示日志 | **日志与诊断** → 控制台模式，重启生效 |
| 选择稳定版或开发版 | **更新** → Release 或 Build。插件与启动器分别检查更新 |

<details>
<summary>控制台、启动配置与实验性 WebView2</summary>

- **控制台** · 默认 `AllocConsole`，关闭窗口会结束启动器。选 `Pipe` 可单独关闭日志窗口，选 `Off` 可停用控制台。
- **启动配置** · 在启动器目录创建无扩展名的空文件 `ApplyConfig`，下次启动会直接使用已有的 `config.json`。`DisableConsole` 文件优先于控制台设置。
- **网页内核** · 默认使用 CefSharp。在「常规」中启用 WebView2 后重启，缺少 Microsoft Edge WebView2 Runtime 时自动回退。此模式支持 F12，不支持原有网络抓包，4399 登录辅助请求与网页不共享 Cookie。

</details>

<details>
<summary>本地构建与调试</summary>

使用 .NET SDK（CI 使用 10.0.x）和 .NET Framework 4.8 开发人员工具包。在仓库根目录打开 PowerShell，按本机情况选择一条命令。

```powershell
# 仅审计源码，无需宿主依赖
.\scripts\Validate-Refactor.ps1 -SkipMainBuild

# 审计并构建 x86 插件。省略 -LauncherDirectory 时使用仓库下的 MCLauncherDebug
.\scripts\Validate-Refactor.ps1 -LauncherDirectory 'D:\Games\MCLauncher'
```

完整构建需要匹配的 `WPFLauncher.exe`、宿主程序集和 WebView2 SDK 文件，详见[项目引用](Mcl.Core/Mcl.Core.csproj)。输出在 `.artifacts/validation`。请勿直接加载生产 DLL 进行测试，详见[构建与验证说明](AGENTS.md)。

</details>

## 反馈与支持

本项目供学习交流，请勿用于非法用途或倒卖。

[提交 Issue](https://github.com/daijunhaoMinecraft/WPFLauncher_Hook/issues) 时请附启动器版本、插件版本和复现步骤，并从日志及截图中移除密码、Cookie 和 Sauth。

[GPL-3.0](LICENSE) · [第三方组件](THIRD-PARTY-NOTICES.md) · [相关项目 FeverLauncherClient](https://github.com/daijunhaoMinecraft/FeverLauncherClient) · [微信赞助](image/sponsor/wechat.png) · [支付宝赞助](image/sponsor/zhifubao.jpg)
