# Koma（コマ · 屏幕分镜）

面向 Windows 的轻量多屏分区与无极吸附工具。名字取自日语「コマ（漫画分镜）」，按屏幕横竖方向划分固定区域，配合直拖吸附、边框联动与全局快捷键管理日常窗口。

> **Koma** is a lightweight, single-file window tiling and snapping utility for Windows 10/11 built with the built-in .NET Framework 4.8 WPF runtime (363 KB, zero external dependencies). Inspired by manga panel layouts (*koma*), it lets you configure landscape and portrait monitors independently with SplitRows (including a lockable top safe zone for tall portrait displays) or SingleRow layouts, frosted-glass drag previews, linked border resizing, smart auto-fit, and Cloud Dancer / Obsidian themes.

## 界面预览

![Koma 主面板与竖屏副屏分镜实景](docs/images/panel_over_desktop.png)

| 浅色主题 · 上下分镜（Cloud Dancer） | 深色主题（Obsidian） |
| :---: | :---: |
| ![浅色主题主界面](docs/images/panel_light_split.png) | ![深色主题主界面](docs/images/panel_dark_split.png) |

| 单层分栏模式 | 快捷键与玩法页 |
| :---: | :---: |
| ![单层分栏模式](docs/images/panel_light_single.png) | ![快捷键与玩法页](docs/images/panel_light_guide.png) |

| 竖屏副屏分镜实景 | 拖拽吸附毛玻璃预览 |
| :---: | :---: |
| ![竖屏副屏分镜实景](docs/images/desktop_vertical_demo.png) | ![拖拽吸附预览](docs/images/snap_preview.png) |

| 浅色托盘菜单 | 深色托盘菜单 |
| :---: | :---: |
| ![浅色托盘菜单](docs/images/tray_light.png) | ![深色托盘菜单](docs/images/tray_dark.png) |

## 主要功能

- **多屏拓扑独立配置**：自动识别横屏与竖屏排列，每块显示器独立开关、独立保存分区比例与间距。
- **双分镜布局模式**：
  - **上下分镜（SplitRows）**：适合竖屏副屏（如 1440×2560），默认预留 25% 顶部安全区并支持锁定顶部留空，中区与下区各自独立左右分栏。
  - **单层分栏（SingleRow）**：适合横屏主屏（如 2560×1440）与多屏并排，清爽全高左右分栏。
- **拖拽吸附与手势**：
  - 支持「直拖吸附 / Shift 吸附 / 仅快捷键」三档模式。
  - 拖动窗口至已启用屏幕分镜区时显示毛玻璃预览框，松手落位。
  - 拖动过程中轻点鼠标右键，临时切换本次吸附状态，自由停靠且不弹出菜单。
  - 拉动相邻两窗中间边框时，另一侧窗口无极联动伸缩。
  - 开启「无极智能贴合」后，贴靠窗口自动补满同分区剩余空位。
- **主题与交互细节**：
  - Cloud Dancer 浅色 / Obsidian 深色双主题。
  - 定制托盘右键菜单，可直接开关任意屏幕或切换主题。
  - 内置「快捷键与玩法」页，方便随时查阅手势与键位。
  - 主面板支持无极缩放并记忆窗口尺寸。
  - 字体采用 Inter（内嵌子集）与微软雅黑组合。
- **防冲突与开机自启**：
  - 一键暂停窗口分区快捷键（打游戏或使用 Blender / CAD 时减少误触），保留 `Win + Alt + S` 常驻。
  - 支持开机静默启动到托盘。
- **轻量与低内存**：
  - 单文件便携版 `Koma.exe`，`371,712` 字节（约 363 KB），免安装零依赖。
  - 静默启动待机内存约 0.8 MB（任务管理器口径）；关闭面板 15 秒后自动销毁闲置窗口并回收工作集，后台约 3 MB（优化前 63.5 MB）。

## 全局快捷键

| 快捷键 | 功能 |
| :--- | :--- |
| `Win + Alt + 1` | 移至当前屏「中区」（单层模式下为全主区） |
| `Win + Alt + 2` | 移至当前屏「下区」 |
| `Win + Alt + 3` | 铺满当前屏「主可用区」 |
| `Win + Alt + 0` | 移至「顶部安全区」 |
| `Win + Alt + ← / →` | 当前分区左 / 右半区（智能补齐剩余空位） |
| `Win + Alt + `` ` `` | 抛至下一块已启用的屏幕（跨屏接力） |
| `Win + Alt + S` | 打开 / 收起 Koma 面板与参考线（常驻） |

## 下载与使用

前往 [Releases](https://github.com/AOLEILIYANUO003/koma-screen/releases) 下载 `v1.0.0` 的 `Koma.exe`。

1. 双击运行 `Koma.exe`（首次启动会自动打开分镜面板）。
2. 所有配置自动保存在同目录的 `config.ini` 中。
3. 随时按 `Win + Alt + S` 或点击系统托盘图标唤出 / 收起面板。

## 系统要求

- Windows 10 / Windows 11（64 位）
- 系统自带 `.NET Framework 4.8`（无需额外安装运行库）

## 从源码构建

仓库使用 PowerShell 脚本调用系统自带的 .NET Framework 64 位 `csc.exe` 直接编译，无需安装 Visual Studio：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建脚本会依次生成多分辨率 `src\app.ico`、打包内嵌 Inter 字体资源、编译根目录 `Koma.exe`，并在 `Release\` 目录输出便携版与 `使用说明.txt`。

## 退出与卸载

- **安全退出**：右键点击系统托盘 Koma 图标，选择「退出 Koma（恢复屏幕工作区）」。程序会自动释放所有屏幕的顶部工作区锁定。
- **卸载**：如曾开启开机自启，请先在面板中关闭「开机自动启动」；安全退出后删除 `Koma.exe` 与同目录 `config.ini` 即可。

## 说明

本工具用 AI 辅助开发完成，欢迎反馈问题或提交改进建议。

## 许可

- 项目源码采用 [MIT License](LICENSE)（Copyright © 2026 AOLEILIYANUO003）。
- 内嵌字体 `src/fonts/Inter-Regular.ttf`、`Inter-Medium.ttf`、`Inter-SemiBold.ttf` 遵循 **SIL Open Font License 1.1**。
