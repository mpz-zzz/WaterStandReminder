# WaterStandReminder · 喝水与防久坐提醒

WaterStandReminder 常驻 Windows 系统托盘，到时间就在屏幕右下角提醒你喝水、起身。浮窗不会抢走键盘焦点，打字时可以继续输入。

**[下载 Windows x64 版 · v1.1.0](https://github.com/mpz-zzz/WaterStandReminder/releases/download/v1.1.0/WaterStandReminder-v1.1.0-win-x64.zip)**　·　[所有发行版](https://github.com/mpz-zzz/WaterStandReminder/releases)

完整解压到固定文件夹，双击 `WaterStandReminder.exe` 即可运行。已包含 .NET 10 桌面运行环境。首次启动默认开启开机自启动，可在设置中关闭。

## 设置与提醒

想一次提醒两件事，可以勾选「同时提醒喝水与起立」，再设置间隔。左图以每 45 分钟提醒一次为例，铃声选用「双声气泡」。点击「测试同时提醒」即可预览右图中的浮窗，不会改变今天的完成次数。

<p align="center">
  <a href="docs/images/settings.png"><img src="docs/images/settings.png" width="48%" alt="v1.1.0 设置界面，每 45 分钟同时提醒喝水与起立，已选择双声气泡铃声，可点击试听"></a>
  <a href="docs/images/combined-reminder.png"><img src="docs/images/combined-reminder.png" width="48%" alt="旧版合并提醒浮窗示例，可确认已喝水并起身，或延后 5 分钟"></a>
</p>
<p align="center">
  <em>左图为 v1.1.0 设置界面，右图为旧版提醒浮窗示例。界面和选项可能随版本更新而变化，请以实际使用的版本为准。</em>
</p>

- **铃声与试听**。内置暖木轻敲、柔音钢琴、双声气泡、林间鸟鸣、轻拨琴弦、静心钟声和清澈水滴 7 款铃声。点击「试听」即可比较音色，不会改变计时。声音默认关闭，勾选「提醒时播放铃声」并点击「保存并应用」后，喝水、起身和合并提醒都会使用所选铃声。
- **分开计时**。默认每 45 分钟提醒喝水，每 50 分钟提醒起身。也可以只开启其中一种提醒。
- **暂时不方便**。在浮窗里点击「延后」，或右键托盘图标，暂停 30 分钟、1 小时、2 小时，或暂停到手动恢复。
- **全屏与空闲**。可以在全屏看视频时继续计时，也可以设置离开电脑多久后重置久坐计时。

首次手动启动时会打开设置窗口。开机自启动默认开启，如需关闭，取消勾选后点击 **保存并应用**。要完全退出程序，请右键托盘图标并选择「退出」。

## 从源码运行

在 Windows 上安装 .NET 10 SDK。在包含本文件的目录打开 PowerShell，执行以下命令。

~~~powershell
dotnet build .\WaterStandReminder.App\WaterStandReminder.App.csproj -c Release
.\WaterStandReminder.App\bin\Release\net10.0-windows\WaterStandReminder.exe
~~~

## 运行测试

核心逻辑在 `WaterStandReminder.Core` 中。`WaterStandReminder.Tests` 是独立的控制台测试程序，需要单独执行。

~~~powershell
dotnet run --project .\WaterStandReminder.Tests\WaterStandReminder.Tests.csproj -c Release
~~~

## 从源码生成依赖 .NET 的精简包

~~~powershell
dotnet publish .\WaterStandReminder.App\WaterStandReminder.App.csproj -c Release --self-contained false -o .\publish
Copy-Item -LiteralPath .\LICENSE -Destination .\publish\LICENSE
~~~

将 `publish` 目录中的程序、DLL、两个 JSON 文件和 `LICENSE` 一起分发。调试符号文件（`.pdb`）可以省略。自行构建的这个精简包需要另装 .NET 10 桌面运行时。页面顶部的 Windows 下载包已包含运行环境。

## 本地数据

设置和当日统计保存在 `%LOCALAPPDATA%\WaterStandReminder\state.json` 中。程序发生未处理异常时会尝试在同一目录写入 `error.log`。

## 开源许可

WaterStandReminder 的原创代码采用 [MIT 许可证](LICENSE)。分发软件副本或其中的实质性部分时，请保留版权声明和许可声明。

第三方依赖各自适用原有许可。
