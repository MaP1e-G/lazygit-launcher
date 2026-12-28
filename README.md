# Lazygit Launcher

一款基于 **.NET 10 (WPF)** 构建的轻量、现代、绿色便携 Windows 图形化 `lazygit` 多仓库拉起工具。

## 界面预览

![列表视图（浅色模式 · 拖选高亮与局部反白）](docs/screenshots/list-light.png)

| 卡片视图（浅色模式） | 树状视图（深色模式） |
| :---: | :---: |
| ![卡片视图](docs/screenshots/cards-light.png) | ![树状视图](docs/screenshots/tree-dark.png) |
| **导入与目录扫描（浅色模式）** | **外观与设置（深色模式 · 自定义强调色）** |
| ![导入与目录扫描](docs/screenshots/import-scan-light.png) | ![外观与设置](docs/screenshots/settings-dark.png) |

## 核心特性

- **现代圆角 UI + 深/浅色模式 + 自定义强调色**：支持 **浅色 / 深色 / 跟随系统** 实时无重启切换（顶栏提供日/夜快捷图标，同步适配 Windows 11 DWM 暗色边框）；内置 8 款精选主题色，支持自定义 HEX 色值与系统调色板，并在深/浅色底面下分别自动优化对比度。
- **可展开 / 收缩胶囊导航栏**：左侧导航栏支持点击左上角按钮平滑展开与收起为图标窄栏，自动记忆状态。
- **列表 / 卡片 / 树状三视图 + 实时筛选**：
  - **列表视图**：内置固定表头（`名称 | 路径 | 操作`），点击「名称」或「路径」表头按自然序升序/降序排序。
  - **卡片视图**：圆角卡片 + 滑动开关，卡片宽度随窗口自动均分列宽。
  - **树状视图**：按文件夹路径层次紧凑展开，支持三态目录勾选框（批量勾选/取消子仓库）、全部展开/折叠以及跨目录拖选反白。
- **高效批量勾选与「选取反白」**：
  - 支持 **全选 / 全不选 / 选取反白**（仅作用于当前筛选可见项目），固定高度提示条确保选中高亮时列表高度恒定零抖动。
  - 列表/树状视图按住鼠标左键上下划选（卡片视图鼠标拉框，均兼容 `Ctrl`/`Shift`）高亮子集后点「选取反白」仅翻转高亮项；未高亮时默认翻转全部可见项。
- **中英双语 i18n（简体中文 / English）**：设置页一键实时切换，无需重启，覆盖主界面、弹窗、提示与系统托盘菜单。
- **灵活的仓库管理**：选择单个文件夹、直接拖放多个文件夹进窗口、扫描父目录自动发现 `.git` 仓库（支持 worktree/submodule，自动去重并跳过构建目录）；支持改名、删除、排序与打开资源管理器。
- **Windows Terminal 多标签页精准拉起 + 托盘单实例**：
  - 支持 **追加到专属窗口**（`wt -w lazygit-launcher`）、**每次新开窗口**（`wt -w new`）与 **当前活跃窗口**（`wt -w 0`）；支持在设置页配置**双击仓库行为**（无动作 / 双击即启动 Lazygit，下拉框预留扩展）。
  - 关闭按钮可配置为「最小化缩入系统托盘」或「直接退出」；重复双击程序自动唤回已有窗口；配置与勾选状态自动保存在同目录 `config.json`。

## 开发与编译

前置要求：Windows 10/11、.NET 10 SDK、Windows Terminal (`wt.exe`)、`lazygit`。

```powershell
# 编译整个解决方案
dotnet build LazygitLauncher.sln -c Release

# 运行核心单元测试
dotnet run --project tests\LazygitLauncher.Tests\LazygitLauncher.Tests.csproj -c Release

# 发布开启 ReadyToRun 预编译的单文件绿色便携版
dotnet publish src\LazygitLauncher\LazygitLauncher.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:DebugType=None -o publish
```
