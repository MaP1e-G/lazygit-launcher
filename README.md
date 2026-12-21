# Lazygit Launcher

一款基于 **.NET 10 (WPF)** 构建的轻量、现代、绿色便携 Windows 图形化 `lazygit` 多仓库拉起工具。

## 核心特性

- **AstrBot 现代圆角 UI + 自定义强调色**：浅灰蓝画布与纯白大圆角卡片体系，内置 8 款精选主题色，并支持自定义 HEX 色值与系统调色板实时切换，自动计算浅底与文字对比度。
- **可展开 / 收缩胶囊导航栏**：左侧导航栏支持点击左上角按钮平滑展开与收起为图标窄栏（参考垂直标签栏交互），并自动记忆状态。
- **列表 / 卡片双视图 + 实时筛选**：
  - 实时按仓库名称或路径过滤，保留隐藏项的勾选状态。
  - 列表视图支持高密度快速浏览；卡片视图复刻圆角卡片 + 滑动开关风格。
- **高效批量勾选与「选取反白」**：
  - 支持 **全选 / 全不选 / 选取反白**（仅作用于当前筛选可见项目）。
  - **选取反白逻辑**：在列表视图按住鼠标左键上下划选（或卡片视图拖动拉框 / `Ctrl` / `Shift` 多选）高亮部分项目时，点击「选取反白」仅翻转高亮项的勾选态；未拖选高亮时，默认翻转全部当前可见项目。
- **灵活的仓库管理**：支持选择单个文件夹、直接拖放一个或多个文件夹进窗口、以及扫描父目录自动发现 `.git` 仓库（支持 worktree/submodule，自动去重与跳过构建目录）；支持改显示名、删除、排序与打开资源管理器。
- **Windows Terminal 多标签页精准拉起**：
  - **追加到专属窗口**（`wt -w lazygit-launcher ...`）：多个终端窗口并存时仍准确追加至专属 Lazygit 窗口。
  - **每次新开窗口**（`wt -w new ...`）或 **追加到当前活跃窗口**（`wt -w 0 ...`）。
  - 标签页标题默认格式 `{name} - Lazygit`（锁定标题避免被覆盖），退出 `lazygit` 自动关闭对应标签页。
- **关闭缩入托盘 + 单实例唤醒 + 绿色便携**：
  - 关闭按钮可配置为「最小化缩入系统托盘」或「直接退出」；托盘支持单击恢复、右键一键启动或退出；重复双击程序自动唤回已有窗口。
  - 配置与勾选状态自动保存至程序同目录 `config.json`。

## 开发与编译

前置要求：Windows 10/11、.NET 10 SDK、Windows Terminal (`wt.exe`)、`lazygit`。

```powershell
# 编译整个解决方案
dotnet build LazygitLauncher.sln -c Release

# 运行核心单元测试
dotnet run --project tests\LazygitLauncher.Tests\LazygitLauncher.Tests.csproj -c Release

# 发布单文件绿色便携版（依赖本机 .NET 10 Desktop 运行时，体积极轻）
dotnet publish src\LazygitLauncher\LazygitLauncher.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o publish
```
