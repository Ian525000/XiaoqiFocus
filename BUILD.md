# 下载校验与源码构建

## 核对运行包

打开[发布页](https://github.com/Ian525000/XiaoqiFocus/releases)，在同一个版本的附件里下载 `XiaoqiFocus-Windows.zip` 和 `SHA256SUMS.txt`。在下载目录打开 PowerShell，执行下面的命令。

```powershell
(Get-FileHash -Algorithm SHA256 -LiteralPath .\XiaoqiFocus-Windows.zip).Hash
Get-Content -LiteralPath .\SHA256SUMS.txt
```

两行的 64 位十六进制值应一致，忽略大小写。不一致时请先不要运行。本版程序无数字签名。校验值用于核对文件内容，不能单独证明发布者身份。

## 在 Windows 上构建

使用 64 位 Windows、Windows PowerShell 5.1 和 .NET Framework 4.8（含 WPF）。脚本使用系统目录 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` 的 C# 编译器和程序集。普通构建无需 Visual Studio、Python 或联网下载依赖。

在源码根目录选择一条命令。若已经启动了这里的程序，先在托盘退出。

```powershell
.\build.ps1 -Test
.\package.ps1
```

第一条命令会运行本地测试、生成图标，把插画和七段提示音嵌入程序。省略 `-Test` 可以只构建。生成的可执行文件是根目录的 `小憩专注.exe`。第二条命令会重新构建并运行测试，检查文件版本后，将运行包和校验清单写入 `dist`。日常发布可以只运行第二条命令。

运行包只含程序、`01-新手指引.png`、`先读我.txt`、`使用说明.md`、`LICENSE.txt` 和 `NOTICE.md`。每次打包都会用隔离的示例任务重新渲染图解，源图为 `tests/WindowsGuide.png`。首次启动页的预览为 `tests/WelcomeGuide.png`。发布前可用这两张图更新仓库的 [Windows 图解](预览/Windows新手指引.png) 和 [首屏预览](预览/新手指引.png)。

### 可选实窗检查

开启交互式 Windows 桌面，先运行带 `-Test` 的构建。下列检查会短暂显示窗口，适合在空闲时分别运行。

```powershell
.\tests\ShellTests.exe
.\tests\DisplayTests.exe
```

前者验证托盘、浮窗、暂停与退出等流程，使用隔离存档和模拟截图。后者用透明窗口检查当前显示器范围、DPI 与四角坐标，需要 Windows 10 1607 或更新版本。

## 从哪里读起

| 内容 | 代码 |
| --- | --- |
| 窗口、倒计时、结算 | [Desk](src/Desk.cs) · [Engine](src/Engine.cs) · [Completion](src/Completion.cs) |
| 新手指引、随包图解 | [Guide](src/Guide.cs) · [ScheduleTests](tests/ScheduleTests.cs) |
| 等 AI 和防分心 | [Wait](src/Wait.cs) · [Urge](src/Urge.cs) · [Practice](src/Practice.cs) · [Guard](src/Guard.cs) |
| 清单、早晚提醒、复盘 | [Planner](src/Planner.cs) · [Schedule](src/Schedule.cs) · [Review](src/Review.cs) |
| 小满、故事与成长 | [Kitty](src/Kitty.cs) · [StoryBook](src/StoryBook.cs) · [Journey](src/Journey.cs) |
| 截图与快捷键 | [Capture](src/Capture.cs) · [SnipEditor](src/SnipEditor.cs) · [Hotkeys](src/Hotkeys.cs) |
| 版本信息 | [AssemblyInfo](src/AssemblyInfo.cs) |
| 随附资源 | [插画说明](art/插画说明.md) · [声音说明](sounds/README.md) |

提交问题时请用虚构的任务描述复现。不要把本机存档、截图中的真实数据、个人路径或密钥放进仓库。
