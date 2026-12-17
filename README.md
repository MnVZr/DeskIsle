# 屿桌 · DeskIsle

Windows 10 / 11 桌面分区工具。用独立悬浮窗收纳常用项目，按需预览并调整桌面图标坐标。使用 C#、WPF 和 Windows Shell，单文件运行。

**[下载 DeskIsle.exe](https://github.com/MnVZr/DeskIsle/raw/refs/heads/main/dist/DeskIsle.exe)** · [使用说明](GUIDE.txt) · [MIT 许可证](LICENSE)

## 快速使用

1. 在安装了 .NET Framework 4.8 或更新版本的 Windows 上打开 `DeskIsle.exe`，无需管理员权限。
2. 点击「我的分区」旁的 ＋，将面板中的项目拖入新分区，或右键指定某类文件的默认分区。
3. 点击分区标题旁的弹出按钮，独立显示、置顶或折叠分区。按 Ctrl+F 搜索，按 F5 重新读取图标。
4. 如需调整原生桌面，点击「整理桌面」，预览顶部紧凑或两侧留中的效果，再选「应用布局」。

日常归类不移动或改名原文件。工具通过文件变化通知同步桌面项目，不会自动重排。悬浮窗独立于壁纸层。

## 兼容性与本地数据

- 依赖 Windows 资源管理器。多屏、自动排列、工作区起点偏移、图标重叠或空间不足时会暂停原生排列，仍可使用分区。
- 上一步坐标备份与设置保存在 `%LOCALAPPDATA%\DeskIsle`。撤销需要桌面项目和屏幕网格与备份匹配。
- 配置和截图可能包含个人路径。反馈问题时请先脱敏。
- 预编译文件未签名，可自行编译或使用 PowerShell 的 `Get-FileHash .\DeskIsle.exe` 对照 [SHA-256](dist/SHA256SUMS)。

## 本地构建

使用 64 位 Windows、.NET Framework 4.8 和 .NET SDK（已用 10.0 SDK 验证）。从仓库根目录运行 PowerShell。

```powershell
.\build.ps1
.\build.ps1 test
.\Test.exe
```

默认构建输出到根目录的 `DeskIsle.exe`。测试会只读检查当前桌面，并在模拟网格中执行 1,000 次排版测试。测试需要交互式 Windows 桌面环境，不会移动桌面图标。

`App.cs` 包含界面、交互与布局应用逻辑，`Engine.cs` 负责 Shell 访问、分区规则、网格计算和本地配置。
