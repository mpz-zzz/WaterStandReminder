# WaterStandReminder

**[下载 WaterStandReminder](https://github.com/mpz-zzz/WaterStandReminder/releases/download/v1.2.3/WaterStandReminder-v1.2.3-win-x64.zip)**　Windows 64 位（x64） · v1.2.3 · ZIP · 约 75.5 MB

## 开始使用

1. 右键点击下载的压缩包，选择「全部提取」，解压到一个固定的文件夹。
2. 打开解压后的文件夹，双击 **`WaterStandReminder.exe`**。看到设置窗口顶部的倒计时，提醒就已启用。

首次使用时，默认每 **45 分钟**提醒一次。点击「测试」可以立即预览提醒，修改设置后点击「保存并应用」。

请保留 `source` 文件夹和旁边的文件，程序运行时会用到它们。如果看不到 `.exe`，请双击图中蓝色选中的 **WaterStandReminder**，它的类型是「应用程序」。

[![在文件夹中双击蓝色选中的 WaterStandReminder.exe](docs/images/reminder-launch.png)](docs/images/reminder-launch.png)

## 软件介绍

WaterStandReminder 会在 Windows 屏幕右下角提醒你喝水、起身活动和看看远处。三项提醒可以合并，也可以分别设置时间。弹窗出现时，你可以继续打字。

<a href="docs/images/combined-reminder.png"><img src="docs/images/combined-reminder.png" width="410" alt="喝水、起身和远眺同时提醒时的浮窗"></a>

### 打开设置

保存后，设置窗口会关闭，程序继续在后台运行。双击电脑右下角时钟旁的提醒图标，就能重新打开设置。找不到图标时，可以先点时钟旁的向上箭头 `∧`，或再次双击 `WaterStandReminder.exe`。

把鼠标停在蓝色圆形图标上，可以查看倒计时或当前状态。

默认开启「开机自动启动」。如果希望手动启动，取消勾选窗口底部的这一项，再点击「保存并应用」。

<a href="docs/images/reminder-settings.png"><img src="docs/images/reminder-settings.png" width="480" alt="设置窗口示例，每 45 分钟同时提醒三件事，浮窗默认停留 2 秒"></a>

### 设置提醒项目和间隔

在「提醒项目」里勾选需要的项目，再选择「提醒方式」。每一行单独计时，间隔可以设置为 1 到 480 分钟。

| 提醒方式 | 设置示例 | 提醒效果 |
| --- | --- | --- |
| 只勾选「喝水」 | 30 分钟 | 每 30 分钟提醒喝水 |
| 全部同时提醒 | 三项都勾选，设为 45 分钟 | 一个浮窗提醒三件事 |
| 喝水和起身同时提醒，远眺单独提醒 | 喝水和起身 45 分钟，远眺 20 分钟 | 两组分别计时 |
| 分开提醒 | 喝水 45 分钟，起身 50 分钟，远眺 20 分钟 | 三项各自计时，同时到点时依次弹出 |

点击每行右侧的「测试」可以预览这组提醒，不会改变正式倒计时。取消全部勾选并保存可以关闭所有提醒。

### 调整浮窗时长和远眺倒计时

浮窗默认停留 **2 秒**。如果来不及点按钮，可以把「浮窗自动消失时长」改成 **5 秒**，或将鼠标移到浮窗上暂停自动关闭。时长可以设为 0.1 到 60 秒，支持小数。

点击「开始远眺」后，浮窗会单独倒数 **20 秒**，计时结束后自动关闭。开启铃声时，结束后还会再响一声。

### 延后或暂停提醒

- **延后一次。** 点击浮窗上的「延后 5 分钟」。延后时间可以设为 1 到 60 分钟，合并提醒时整组一起延后。
- **暂停所有提醒。** 右键点击蓝色圆形图标，选择「专注免打扰（暂停）」，可以暂停 30 分钟、1 小时、2 小时，或暂停直至手动恢复。要提前恢复，在同一菜单中点击「恢复提醒」。
- **只在指定时段提醒。** 勾选「仅在指定时段提醒」，填写开始和结束时间，例如 `09:00` 到 `18:00`。时间段可以跨过午夜。

### 铃声、全屏和空闲设置

- **铃声**默认是「暖木轻敲」。下拉菜单里有 7 种声音，选一种点「试听」。想只看浮窗，就取消勾选「提醒时播放铃声」。
- **全屏看视频**时，即使很久没动鼠标，默认也会继续计时并弹窗。想整场都不被打扰，可以在托盘图标的右键菜单里暂停提醒。
- **离开电脑**一段时间后，起身和远眺的计时可以重新开始。「无操作时重置久坐和远眺计时」默认是 5 分钟，填 `0` 可以关闭这个功能。

### 查看倒计时和退出程序

| 操作 | 方法 |
| --- | --- |
| 查看距离下次提醒还有多久 | 双击蓝色圆形图标，查看设置窗口顶部的倒计时 |
| 关闭设置窗口，继续提醒 | 修改设置后点击「保存并应用」，没有修改时直接关闭窗口 |
| 完全退出 | 右键点击蓝色圆形图标，选择「退出」 |

<details>
<summary>找不到程序或没有收到提醒</summary>

如果看不到 `.exe`，在解压后的文件夹里找到名称为 `WaterStandReminder`、类型为「应用程序」的文件。请将它和解压出来的其他文件放在一起。

双击蓝色圆形图标，查看设置窗口顶部的状态。如果显示已暂停、当前处于非提醒时段或未开启任何提醒，检查暂停菜单、指定时段和提醒项目。倒计时正常时，可以把浮窗时长改为 5 秒，再点击「测试」。

</details>

<details>
<summary>已经装过旧版，怎样保留设置？</summary>

右键点击旧版在任务栏右下角的图标，选择「退出」。把新版完整解压到一个新文件夹，双击其中的 `WaterStandReminder.exe`。原有设置会保留，倒计时从头开始。想使用图中的浮窗时长，可以将「浮窗自动消失时长」改为 2 秒，点击「保存并应用」。

设置保存在 `%LOCALAPPDATA%\WaterStandReminder\state.json`。如果程序发生未处理的错误，会尝试在同一文件夹写入 `error.log`。

[查看各版本的下载文件和更新说明](https://github.com/mpz-zzz/WaterStandReminder/releases)

</details>

<details>
<summary>开发者说明 · 从源码运行、测试和打包</summary>

#### 从源码运行

在 Windows 上安装 .NET 10 SDK。在包含本文件的目录打开 PowerShell，执行以下命令。

~~~powershell
dotnet build .\WaterStandReminder.App\WaterStandReminder.App.csproj -c Release
.\WaterStandReminder.App\bin\Release\net10.0-windows\WaterStandReminder.exe
~~~

#### 运行测试

核心逻辑在 `WaterStandReminder.Core` 中。`WaterStandReminder.Tests` 是独立的控制台测试程序，需要单独执行。

~~~powershell
dotnet run --project .\WaterStandReminder.Tests\WaterStandReminder.Tests.csproj -c Release
~~~

#### 从源码生成依赖 .NET 的精简包

~~~powershell
dotnet publish .\WaterStandReminder.App\WaterStandReminder.App.csproj -c Release --self-contained false -o .\publish
Copy-Item -LiteralPath .\LICENSE -Destination .\publish\LICENSE
~~~

将 `publish` 目录中的程序、DLL、两个 JSON 文件和 `LICENSE` 一起分发。调试符号文件（`.pdb`）可以省略。自行构建的这个精简包需要另装 .NET 10 桌面运行时。页面顶部的 Windows 下载包已包含运行环境。

###### 制作页面顶部的 Windows x64 便携包

~~~powershell
dotnet publish .\WaterStandReminder.App\WaterStandReminder.App.csproj -c Release -r win-x64 --self-contained false -p:AppHostDotNetSearch=AppRelative '-p:AppHostRelativeDotNet=source\runtime' -o .\portable
~~~

在 `portable\source` 中放入本版本源码、说明及许可证。根据[微软 .NET 10 版本清单](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json)，下载同版本的 .NET Runtime 和 Windows Desktop Runtime 两个 win-x64 ZIP 包，校验 SHA-512 后一起解压到 `portable\source\runtime`，保留原有目录结构和许可文件。v1.2.3 使用 10.0.16。将 `portable` 内的所有文件和文件夹一起压缩。

</details>

---

**开源许可**

WaterStandReminder 的原创代码采用 [MIT 许可证](LICENSE)。分发软件副本或其中的实质性部分时，请保留版权声明和许可声明。

第三方依赖各自适用原有许可。
