# 莉奈娅启动器 · WinUI 3 界面复刻

用 C# + XAML（WinUI 3 / Windows App SDK）按 1309×871 参考图 1:1 搭建的启动器首屏。已接入用户提供的图标资源集与角色立绘。

![首屏预览](docs/images/launch-window.png)

## 当前实现

- **壳层**：1309×871 DIP 固定窗口，居中启动；保留 DWM 圆角边框与阴影、去掉系统标题栏/系统按钮，自绘最小化与关闭按钮；标题栏可拖动；按显示器 DPI 等比放大；不可最大化（与参考图一致）。
- **左侧栏**：圆形角色头像、标题/副标题/版本胶囊、5 项分类导航（选中态白卡 + 珊瑚粉竖条 + 粗体标签）、底部半透明状态卡、版本号。
- **启动页**：页头、`开始游戏` 卡片（路径输入、浏览、5 个预设胶囊、参数输入、主按钮）、`快速开关` 卡片（4 个拨动开关 + 目标帧率输入）、页脚提示。
- **交互**：
  - 5 个导航项可切换；`启动` 页为完整实现，另外 4 页为统一风格的占位页。
  - 预设胶囊单选并回填额外启动参数（全屏 / 无边框 / 1600×900 / 1280×720 / 默认），再次点击已选项保持选中。
  - 拨动开关支持真实点击与键盘 Space/Enter；`PillToggle` 用指针按下/抬起实现，快速连点不会吞掉第二次点击。
  - 目标帧率只接受数字（最多 3 位），失焦时归一化到 1–999。
  - `浏览...` 使用 Windows App SDK 的 `Microsoft.Windows.Storage.Pickers.FileOpenPicker`（适配非打包桌面应用），选中 exe 后写回路径框；取消返回原界面。
  - `原神启动!` / `结束游戏` / `打开目录` 接 `MockLaunchService` 演示状态机，状态行、状态点与说明文字实时更新。
  - 11 个图标槽位已由提供的素材补齐（去背 PNG）；`F12` 仍保留给空白槽位显示调试描边。
- **字体**：全局使用 [Mochi Mono](https://github.com/Euphrosina/mochi-mono)（SIL OFL 1.1）。`Regular` 与 `Bold` 分别打包在 `Assets/Fonts/`，通过 `ms-appx:///Assets/Fonts/...#Mochi Mono` 引用，不写入系统字体目录。
- **程序图标**：由角色立绘生成多尺寸 `Launcher.ico`，嵌入 exe 并设置到窗口/任务栏。

## 运行与构建

环境：Windows 11 x64、.NET SDK 10（工程目标 `net8.0-windows10.0.26100.0`）、Windows SDK 10.0.26100、NuGet 可用。WinUI 3 工程手工搭建（本机未安装 WinUI 模板），依赖：

- `Microsoft.WindowsAppSDK` 2.2.0（非打包、自包含）
- `CommunityToolkit.Mvvm` 8.4.2
- `WinUIEx` 2.9.1

```powershell
# Debug
dotnet build .\src\LinneaLauncher\LinneaLauncher.csproj -c Debug -p:Platform=x64
.\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0\LinneaLauncher.exe

# Release
dotnet build .\src\LinneaLauncher\LinneaLauncher.csproj -c Release -p:Platform=x64
.\src\LinneaLauncher\bin\x64\Release\net8.0-windows10.0.26100.0\LinneaLauncher.exe
```

## 图标与素材

图标来源、槽位对照、去背算法与替换方式见 [docs/icon-slots.md](docs/icon-slots.md)。

- 原始输入：`source-assets/icon-sheet.jpg`、`source-assets/character-art.jpg`
- 处理脚本：`python .\tools\process_icons.py`
- 处理结果预览：`docs/images/icons-processed.png`（12 枚去背母版 + 头像 + 爱心）
- 槽位成品：`src/LinneaLauncher/Assets/Icons/<slot-id>.png`（由 `IconSlot` 自动发现）
- 12 枚图标母版与头像/爱心：`docs/icons/`
- 说明：资源集中的「应用图标」带原作者 “R” 标记，仅作为母版留档；程序图标改由角色立绘直接生成。

替换图标时直接覆盖 `Assets/Icons/<slot-id>.png` 并重新构建即可，无需改 XAML；也支持放入 `.svg` / `.jpg` / `.webp`。

## 目录结构

```text
LinneaLauncher.sln
src/LinneaLauncher/
  App.xaml(.cs)、MainWindow.xaml(.cs)、Program.cs、app.manifest
  Views/        LaunchPage、SectionPlaceholderPage
  Controls/     IconSlot、PillToggle、NavItem
  Styles/       Tokens.xaml、Controls.xaml
  ViewModels/   MainViewModel、LaunchViewModel
  Services/     LauncherServices.cs（文件选择器、Mock 启动服务）
  Assets/       Background、Fonts、Icons、Launcher.ico
docs/
  icon-slots.md、icons/（母版）、images/（预览图）
tools/
  process_icons.py、gen_background.py、capture.ps1
  ui_test.ps1、pointer_test.ps1、picker_test.ps1
source-assets/  用户提供的两张原始图
artifacts/      本地截图与测试输出（已加入 .gitignore）
```

## 测试与验收

`tools/` 下保留三套自动化脚本；都需要先启动应用（Release 或 Debug 均可）：

| 脚本 | 覆盖内容 |
|---|---|
| `tools/ui_test.ps1` | UI Automation：控件可访问性、4 个拨动开关、5 个预设胶囊与参数回填、FPS 输入、导航切换、启动/结束/打开目录状态流、自定义最小化/关闭（脚本结束时关闭应用） |
| `tools/pointer_test.ps1` | 真实鼠标：开关快速连点、胶囊点击、真实键入 144/1a2b 验证、导航点击、标题栏拖动、自绘最小化/关闭（会短暂移动光标；脚本结束时关闭应用） |
| `tools/picker_test.ps1` | 真实点击 `浏览...`：打开系统选择器、ESC 取消、再次打开并通过子控件选择 `C:\Windows\System32\notepad.exe` 验证路径回写（应用保持运行） |

```powershell
# 示例：启动应用后运行真实指针测试
powershell -NoProfile -ExecutionPolicy Bypass -Command "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; & '.\tools\pointer_test.ps1'"
```

- 截图脚本：`tools/capture.ps1 -Out <png>`，优先用 `PrintWindow(PW_RENDERFULLCONTENT)` 读取窗口自身合成表面，不受其它窗口遮挡影响。
- 图标处理脚本：`tools/process_icons.py`（Pillow + NumPy + SciPy）；背景重建脚本：`tools/gen_background.py`。
- 像素对照：1309×871 客户端截图与参考图对比，整图平均绝对误差 MAE 约 5.5/255；标题栏区域 MAE 约 0.65；剩余差异主要来自 Mochi Mono 与原字体的字形差别以及图标重绘风格。
- 多 DPI：窗口物理尺寸按 `GetDpiForWindow/96` 缩放，保持 1309×871 DIP 布局；本机为 100% 缩放，125%/150% 通过逻辑尺寸一致性保证。
- 预览图：`docs/images/launch-1309x871.png`（纯客户端 1309×871）、`docs/images/launch-window.png`（圆角 + 阴影合成示意）。

## 说明

- 真实启动、注入与进程管理尚未接入，当前由 `MockLaunchService` 模拟状态；后续替换 `ILaunchService` 实现即可。
- 其余四个分类页目前只保留统一页头与占位卡片。
- 现有 `repos/FocalorsLauncher` 仓库未做修改，仅参考其 WinUI 3 工程配置。
