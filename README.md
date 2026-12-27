# 莉奈娅启动器 · WinUI 3 界面 + 本地版功能

用 C# + XAML（WinUI 3 / Windows App SDK）按 1309×871 参考图 1:1 搭建的启动器界面，现已接入
[FocalorsLauncher（芙卡洛斯启动器 · 离线本地版）](../repos/FocalorsLauncher) 的本地版功能：
真实启动/注入、单页插件设置、米游社账号与一键/自动签到。

![首屏预览](docs/images/launch-window.png)

## 下载 / 安装

安装包（GitHub Release）：[v1.5.0 · LinneaLauncher-Setup-1.5.0-x64.exe](https://github.com/xiaoyinzhuren/LinneaLauncher/releases/download/v1.5.0/LinneaLauncher-Setup-1.5.0-x64.exe)（88.1 MB；SHA256 `43CFB07C66AE746151A037094932787ABE12DD1EB65125051F2CF023496DCF9A`）

- 双击安装：按用户安装到 `%LocalAppData%\Programs\LinneaLauncher`（无需管理员权限），创建开始菜单快捷方式（桌面快捷方式可选），带卸载程序；安装时检测 .NET 8 Desktop Runtime (x64)，缺失会提示下载地址。
- 运行环境：Windows 10/11 x64 + .NET 8 Desktop Runtime (x64)（与原版 FufuLauncher 相同）。
- 安装包由仓库内 `installer/LinneaLauncher.iss`（Inno Setup 6）编译：`ISCC.exe installer\LinneaLauncher.iss`；打包输入是 Release 输出（去掉 `*.log` / `*.pdb` / `LinneaLauncher.exe.WebView2`，插件 INI 取 `LocalFiles` 默认值）。

## 功能页

| 导航 | 内容 | 状态 |
| --- | --- | --- |
| **启动** | 游戏路径（记忆到设置）、启动参数/预设胶囊（**默认 1920×1080 / 16:9**——BetterGI 推荐分辨率；胶囊：全屏 / 无边框 / 1920×1080 / 1280×720 / 默认，记忆到设置并在重启后恢复；旧的 1600×900 存档自动迁移到 1920×1080）、真实启动（普通启动 / `--elevated-inject` 注入启动）、结束游戏、运行状态轮询（PID）、4 个快捷开关直写插件 INI；左侧栏状态卡上方有「原粹树脂 / 每日委托」小组件（图标取自原项目 DailyNote 图标 URL：`daily.resin` / `daily.task`） | 已接入 |
| **插件** | 单页承载两类插件：顶部切换「主插件 · 功能」（`Plugins/FuFuPlugin/config.ini`，66 项：45 开关 / 7 下拉 / 14 输入框，分 帧率与画面 17 / 视角与镜头 19 / 玩法与快捷 27 / DEV 3）与「帧率显示 FPS」（`Plugins/FPS/config.ini`，10 项：6 开关 / 1 下拉 / 3 输入）；搜索、恢复默认、按类型生成控件、写回不丢格式 | 已接入 |
| **签到** | 米游社账号绑定：Cookie 粘贴 + 服务器选择，或「米游社登录」（WebView2 打开官方通行证页，扫码/验证码登录成功后抓取 mihoyo.com Cookie 自动添加账号，取自原版 LoginQrWindow.WebPassport 流程）；设为当前/移除、一键签到、每账号每项结果、全部账号开关、启动时自动签到（成功后记录当日日期，同日不重复）、社区签到遇到极验时弹出验证窗口（WebView2） | 已接入 |
| **数据** | 实时便笺卡片（原粹树脂 / 每日委托 / 洞天宝钱 / 探索派遣 / 参量质变仪，读取当前选中角色）+ 刷新；不绑定账号时显示可读提示 | 已接入 |
| **设置** | **BetterGI 联动**（启用联动 / 启动延迟 0–60 秒 / 退出游戏时关闭 BetterGI；启动游戏后按延迟 `bettergi://start`，退出游戏时按开关结束 BetterGI 进程；完整复刻原版设置键 `IsBetterGIIntegrationEnabled` / `BetterGIStartupDelaySeconds` / `IsBetterGICloseOnExitEnabled`）、数据目录与插件目录（可打开）、版本与来源说明 | 已接入 |

## 工程结构

```text
LinneaLauncher.sln
src/LinneaLauncher/             WinUI 3 壳（1309×871 固定窗口、侧栏、5 个导航页）
  Views/                        LaunchPage / PluginPage / CheckinPage / DataPage / SettingsPage
  ViewModels/                   MainViewModel、LaunchViewModel、CheckinViewModel、DataViewModel
  Services/                     ILaunchService + RealLaunchService（包 GameLaunchEngine）
  Controls/ Assets/ Styles/     现有控件、图标、Mochi Mono 字体、设计 token
src/LinneaLauncher.Core/        本地版服务层移植（无界面，从 FufuLauncher MIT 源码复制并裁剪）
  AppRuntime.cs                 把 Core 接到壳层的桥（FufuLauncher.App.Services / MainWindow）
  Services/Launcher/            GameLaunchEngine（启动/注入/判定/进程）、ElevatedInjectionRunner（--elevated-inject）、PluginConfigStore
  Services/Plugins/  Services/Checkin/  Services/Account/  Services/MiHoYo/   上游原样移植
  Helpers/ Models/ Data/ Strings/ LocalFiles/ Assets/Trust/                  上游原样移植
  LinneaLauncher.Core.csproj    含 <Compile Remove> 清单：剔除依赖 ViewModels/Views/窗口的上游文件
tests/LinneaLauncher.Core.Tests/ xUnit：插件 INI 往返 / 66 项 / 版本匹配 / 自动签到策略 / BetterGI 16:9 判定（34 用例）
tests/TestGame/                  “YuanShen.exe” 替身，用于 UI 测试里真实启动/结束流程
tools/                           ui_test / pointer_test / picker_test / plugin_test / checkin_test
installer/                       Inno Setup 6 安装包脚本（LinneaLauncher.iss + ChineseSimplified.isl）
```

### 数据目录（独立，不共用）

本启动器使用自己的数据根目录 `%LocalAppData%\LinneaLauncher`（`LocalProfile.cs`：`LinneaLauncher` / 预览 `LinneaLauncher.Preview`），
账号、Cookie（DPAPI 加密）、`LocalSettings.db`、设备指纹等都只在这里，与本地版/原版 FufuLauncher（`%LocalAppData%\FufuLauncher`、
`FufuLauncher.Local`）互不共用文件。首次启动时若新目录不存在，会把旧共享目录名 `%LocalAppData%\FufuLauncher.Local` 里的数据
一次性复制过来（旧目录原样保留、之后不再读写）。设置环境变量 `FUFU_TEST_RECT=1` + `FUFU_TEST_PROFILE_HOME=<dir>` 时切到隔离的
`<dir>\LinneaLauncher.Preview`，自动化测试都用这个模式，不碰真实配置。

### 插件配置

- 默认值随包：`LocalFiles/config.ini`（主插件，66 项）、`LocalFiles/fps-config.ini`（帧率显示插件）。首次打开对应插件页时自动生成
  `Plugins/FuFuPlugin/config.ini` / `Plugins/FPS/config.ini`；`恢复默认` 用各自随包默认值覆盖。
- 帧率显示插件：`Plugins/FPS/FPS.dll`（DX11 Present 钩子浮层，来自已安装的 FufuLauncher 的 `FPS.disabled`，sha256 78f08fd1…）；由 Launcher.dll 的注入扫描按 `Plugins/**/config.ini` 自动一并注入（实测一次注入 2 个插件）。
- 写回走上游 `PluginConfiguration.SaveAsync`：保编码/换行/注释，仅替换 `Value =` 行，写前用
  `PluginConfigGuard.TryRepairText` 按基线修复；缺失选项补回、未知选项移除。
- 持久化约定：每次改动立即保存（无防抖）；每次进入插件页重新读盘（避免用旧内存快照覆盖启动页快捷开关写进同一份 INI 的值）；切换插件视图前先落盘。
- 已实现的范围校验：TargetFps 1–999、RenderScaleValue 0.01–1.0、FOV 30–150、
  CameraOffsetX ±5 / Y −1.5–5 / Z −3–5、CameraMaxDistance 1–50。
- 开发者项（插件页筛选「DEV」，默认 0/关，来自插件 INI 本身）：
  - `[DebugConsole]`：注入后 `OpenConsole("Unlocker Heartbeat System")` 给游戏进程挂控制台，输出模块/热重载/功能调试日志（同时写 `heartbeat.log`）；
  - `[DumpOffsets]`：下次注入初始化时在 `Plugins\FuFuPlugin\offsets.txt` 写表头，之后每解析一个 Hook 追加 `名称 = 模块+0x偏移  -> [指令信息]`（`Hooks.cpp:577` / `LogOffset`），供适配新游戏版本、配合 `tools/offset_reloc.py` 迁移偏移；
  - `[DEV]`：纯说明文本，不是开关。插件以 `GetPrivateProfileIntA("<键>","Value",…,dll 同目录\config.ini)` 读取，与启动器 INI 结构一致；UI 实测切换即写回 `Value=1/0`。

## 构建与运行

环境：Windows 11 x64、.NET SDK 8 + 10（工程目标 `net8.0-windows10.0.26100.0`）、Windows SDK 10.0.26100。

```powershell
dotnet build .\src\LinneaLauncher\LinneaLauncher.csproj -c Debug -p:Platform=x64
.\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\LinneaLauncher.exe
```

- 启动页注入流程：若输出目录缺 `Launcher.dll` 或插件 DLL，会自动退回普通启动（状态栏可见“未检测到插件本体”）。
- 单实例：`Program.cs` 用 `AppInstance.FindOrRegisterForKey` 互斥（键 `LinneaLauncher`，测试预览档 `LinneaLauncher.Preview`，仅属于本启动器），第二次启动会被重定向并退出，避免两个进程同时写同一份 `LocalSettings.db`。
- 社区签到验证码：`CommunityCheckinService.CaptchaHandler` 由壳层指向 `MiyousheVerificationWindow.ShowOnMainThreadAsync`（内嵌 WebView2 加载极验 SDK v3/v4，成功后把校验结果回传给服务重试；窗口取消则返回失败）。
- `--elevated-inject <gameExe> -- <args...>` 由 `ElevatedInjectionRunner` 处理（复刻上游流程：
  同名 DLL 冲突检查 → 解析插件 DLL → 信任策略（默认 Off）→ `Launcher.dll` 注入）。
- 主程序输出经 `FlattenCoreContent` 目标把 `LinneaLauncher.Core\*` 内容平铺到 `AppContext.BaseDirectory`，
  使 `LocalFiles/`、`Strings/`、`Assets/Trust/` 路径与上游一致。

## 测试

| 脚本 | 覆盖内容 |
|---|---|
| 隔离约定 | UI 测试均在 `FUFU_TEST_RECT=1` + `FUFU_TEST_PROFILE_HOME=artifacts/test-profile`（`LinneaLauncher.Preview`）下运行，不读写真实配置；`ui_test` / `plugin_test` / `persist_test` 开头快照 `Plugins\FuFuPlugin\config.ini`、`Plugins\FPS\config.ini`，结束按字节还原（实测跑完哈希不变）。需要用真实账号验证时，复制一份到 `artifacts/verify-profile/LinneaLauncher.Preview/Data` 并把副本里的 `AutoCheckinOnStart` 置 false，再以预览档运行 |
| `tools/ui_test.ps1` | 控件可访问性、拨动开关、预设胶囊、FPS 输入归一、导航到插件/签到/数据/设置页、**真实启动 TestGame → PID → 结束游戏**、打开目录、自绘最小化/关闭 |
| `tools/pointer_test.ps1` | 真实鼠标：开关连点、胶囊、键入 144/1a2b、真实点击导航到插件页、标题栏拖动、最小化/关闭 |
| `tools/picker_test.ps1` | 真实点击 `浏览...` → 系统选择器 → ESC 取消 → 选择 notepad.exe 回写路径 |
| `tools/plugin_test.ps1` | 插件页：开关/文本写回 `config.ini`、恢复默认、启动页快捷开关联动同一份 INI、跨页保存不覆盖（启动页快捷开关→插件页保存后仍保持）、分类筛选后的控件数量（8/3/9）；切到「帧率显示 FPS」页验证 10 项、开关写回 `Plugins\FPS\config.ini`、恢复默认 |
| `tools/checkin_test.ps1` | 签到页：无账号提示、添加测试账号（`account_id=900000001`）、当前标记、全部账号/自动签到开关、移除账号（可重复运行） |
| `tools/persist_test.ps1` | 重启持久化：选 1280×720 预设 + 切换插件开关 → 关闭按钮退出 → 重新打开，校验启动参数/预设胶囊/插件开关/`config.ini` 全部保持 |
| `dotnet test tests\LinneaLauncher.Core.Tests` | 66 项解析、改值保存只改 `Value`、行数/段顺序不变、布尔解析、虚拟键目录、版本规则匹配（7.3 / 7.3.x / 范围）、FPS 插件 10 项解析、BetterGI 16:9 分辨率判定（9 组）、自动签到日期策略（6 组）、设置日期往返（共 34 用例） |

运行 UI 脚本前需先启动应用；测试脚本假定初始在「启动」页。真实启动流程需要先构建替身：

```powershell
dotnet build .\tests\TestGame\TestGame.csproj -c Release -o .\artifacts\test-game
```

隔离运行（避免写真实账号数据）：

```powershell
$env:FUFU_TEST_RECT='1'; $env:FUFU_TEST_PROFILE_HOME='D:\GameStudy\yuans\artifacts\test-profile'
Start-Process .\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\LinneaLauncher.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\plugin_test.ps1
```

## 许可与来源

- 界面壳：沿用原界面工程。
- `src/LinneaLauncher.Core`：大量文件直接来自 `FufuLauncher/FufuLauncher`（MIT，文件头保留），
  通过 `LinneaLauncher.Core.csproj` 的 `<Compile Remove>` 剔除未移植/依赖界面的部分；改动文件：
  `ResourceExtensions` 原样、`CommunityCheckinService`（去掉验证窗口依赖，默认返回 null）、
  `VirtualKeyCatalog`（补 `VirtualKeyOption`）、`PluginConfigGuard`/`PluginGameVersionGuard`（去掉 `Application.Current is App`/`App.Host` 依赖）等。
- 游戏插件本体（`FufuLauncher.UnlockerIsland`，AGPL-3.0）仍作为外置 DLL 加载，未并入本工程源码。
