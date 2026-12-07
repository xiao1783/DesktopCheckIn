# DesktopCheckIn

一个 Windows 命令行工具，用于 WorkBuddy、豆包电脑版和 TRAE 中国版 Work 的每日签到。
程序通过 Windows UI Automation 操作已登录客户端里的签到按钮，读取客户端的结果后记录当天状态。

## 环境

- Windows 10 或 11 x64，使用系统自带的 .NET Framework 4.x 编译器。
- 使用对应产品的中文界面，提前登录，而且账号中有每日签到入口。
- 运行时需要可交互的 Windows 桌面。锁屏、软件升级或活动入口变动可能导致识别失败。

TRAE 未运行时，程序会用 `--force-renderer-accessibility` 打开它。若要手动打开，再用程序签到，请从 PowerShell 运行以下命令。如果 TRAE 已正常启动，请先保存工作并退出该实例。

```powershell
& "$env:LOCALAPPDATA\Programs\Trae CN\Trae CN.exe" --force-renderer-accessibility
```

程序按各应用的默认用户安装路径识别客户端。自行更改过安装路径时，可调整对应的 `src/*CheckIn.cs`。

## 编译和运行

在仓库根目录打开 PowerShell：

```powershell
.\build.ps1
.\bin\DesktopCheckIn.exe
.\bin\DesktopCheckIn.exe workbuddy
.\bin\DesktopCheckIn.exe doubao
.\bin\DesktopCheckIn.exe trae
```

不带参数或使用 `all` 会顺序运行三项。一项失败时，其余项仍会尝试。
使用 `trae --check` 等参数可以检查界面而不领取，TRAE 检查可能打开客户端或账号菜单。WorkBuddy 和豆包检查签到卡片，已领取后卡片可能移除。

## 每日定时

在 Windows 任务计划程序里创建每日任务，选择「只在用户登录时运行」。操作的程序路径填 `DesktopCheckIn.exe` 的绝对路径，参数留空即可顺序运行三项。也可拆成多个任务，分别传入 `workbuddy`、`doubao` 或 `trae`。

结果保存在 `%LOCALAPPDATA%\WorkBuddyCheckIn`、`%LOCALAPPDATA%\DoubaoCheckIn` 和 `%LOCALAPPDATA%\TraeCheckIn` 中的 `check-in.log`。日期记录按 Windows 用户和产品保存，适合每个产品使用一个已登录账号。同日确认签到后再次运行会跳过。

退出码 `0` 表示全部所选操作成功或当天已签到，`1` 表示至少一项失败，`2` 表示命令行参数错误。

## 源码

- `src/Program.cs` 负责命令行入口、运行互斥、签到日期和日志。
- `src/*CheckIn.cs` 分别实现三个客户端的界面识别和结果确认。

程序不要求提供密码或 Cookie，也不使用屏幕截图或固定坐标。WorkBuddy 领取时会把窗口切到前台，并通过 UI Automation 定位按钮后短暂移动鼠标，点击完成后恢复指针位置。请在对应活动允许的范围内使用，领取资格、奖励与有效期以客户端显示为准。
