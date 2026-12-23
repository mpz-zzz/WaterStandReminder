# WaterStandReminder · 喝水、起身与远眺提醒

WaterStandReminder 常驻 Windows 系统托盘，到时间就在屏幕右下角提醒你喝水、起身或远眺。浮窗不会抢走键盘焦点，打字时可以继续输入。

**[下载 Windows x64 版 · v1.2.0](https://github.com/mpz-zzz/WaterStandReminder/releases/download/v1.2.0/WaterStandReminder-v1.2.0-win-x64.zip)**　·　[更新说明与校验值](https://github.com/mpz-zzz/WaterStandReminder/releases/tag/v1.2.0)　·　[所有发行版](https://github.com/mpz-zzz/WaterStandReminder/releases)

完整解压到固定文件夹，双击 `WaterStandReminder.exe` 即可运行。已包含 .NET 10 桌面运行环境。首次启动默认开启开机自启动，可在设置中关闭。

**从旧版升级**时，请先右键托盘图标选择「退出」，再将新版完整解压到原程序目录，启动 `WaterStandReminder.exe`。原有设置和当日统计会保留，倒计时重新开始。新版默认开启远眺提醒，可在「提醒项目」中取消勾选。

## 设置与提醒

### 自由组合提醒

双击托盘图标，在「提醒项目」中勾选喝水、起身活动、远眺护眼中的任意几项，再选择「提醒方式」。每行对应一个倒计时，可设为 1–480 分钟。点行末的「测试」即可预览这组浮窗，测试不会改变倒计时或完成次数。点「保存并应用」后生效。

| 提醒方式 | 设置示例 | 提醒效果 |
| --- | --- | --- |
| 分开提醒 | 喝水 45 分钟、起身 50 分钟、远眺 20 分钟 | 各自计时。恰好一起到点时依次弹出，分别确认 |
| 全部同时提醒 | 三项都勾选，每 30 分钟 | 一个浮窗提醒三件事，延后和完成对整组生效 |
| 两项同时，另一项单独 | 喝水和起身每 45 分钟，远眺每 20 分钟 | 任意两项可组合，第三项独立计时 |

只选一项时直接填写间隔。取消全部勾选可关闭提醒。旧版的「同时提醒喝水与起立」会自动转换成喝水和起身一组，保留原有合并间隔。每个项目只参与一个倒计时。

### 远眺护眼

远眺默认每 20 分钟提醒一次。点击「开始远眺」，看向约 6 米外的物体 20 秒。开启铃声后，计时结束会再响一声。同组包含其他项目时，先完成对应动作，再开始远眺。完整计时后同组每项各记一次，延后、取消或忽略均不计数。默认时长和距离参考[美国国家眼科研究所的 20-20-20 建议](https://www.nei.nih.gov/eye-health-information/healthy-vision/nei-for-kids/healthy-vision-tips)。

### 新版界面

<p align="center">
  <a href="docs/images/settings.png"><img src="docs/images/settings.png" width="49%" alt="喝水和起身共用 45 分钟倒计时，远眺单独每 20 分钟提醒一次"></a>
  <a href="docs/images/combined-reminder.png"><img src="docs/images/combined-reminder.png" width="42%" alt="选择全部同时提醒时，三项共用一个浮窗，可以开始远眺或延后"></a>
</p>

左图演示两项一起、另一项单独提醒。右图演示选择「全部同时提醒」时的浮窗。

### 其他设置

- **铃声与试听**。内置暖木轻敲、柔音钢琴、双声气泡、林间鸟鸣、轻拨琴弦、静心钟声和清澈水滴 7 款铃声。点击「试听」即可比较音色，不会改变计时。声音默认关闭，勾选「提醒时播放铃声」并点击「保存并应用」后，所有提醒都会使用所选铃声。
- **暂时不方便**。在浮窗里点击「延后」，或右键托盘图标，暂停 30 分钟、1 小时、2 小时，或暂停到手动恢复。
- **全屏与空闲**。可以在全屏看视频时继续计时，也可以设置离开电脑多久后重置久坐和远眺计时。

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
