# ZBook 静音指示灯

[English](README.md)

这是一个为惠普 ZBook 笔记本电脑编写的小工具，用于恢复扬声器和麦克风静音 Fn 按钮及指示灯。

<h3 align="center">
<img src="assets/muteKeys.png" width="400" >
<br>
</h3>

制造商提供的原生驱动在 Windows 11 的特定版本失效，此工具通过捕获键盘输入和原生驱动的API重新实现该功能，并且十分轻量化，仅占用很少的系统资源。

## 选择版本

从 v0.1.0 开始，本程序分为两个版本，区别为麦克风静音按钮(F8)的功能。

| 版本 | 麦克风键控制什么 | 备注 |
| --- | --- | --- |
| **标准版** · `ZBookMuteLeds.exe` | Windows 的默认录音设备和默认通信设备 | 这是最接近原厂驱动的行为。当您希望该 F8 钮控制内置和外置麦克风时请选择标准版。|
| **经典版** · `ZBookMuteLeds.Classic.exe` | 内置麦克风输入。| 经典版在启动时查找提供 LED 接口的声卡所对应的录音端点。当您只希望 F8 按钮控制内置麦克风及 3.5 mm 输入时请选择经典版。|

Windows 系统允许分别指定默认录音设备和默认通信设备。标准版中，按键会将两者都静音，如果二者之一未静音或都未静音。所有目标均已静音时，按键会将它们都解除静音。两个默认角色指向同一输入时只切换一次。当且仅当二者都静音时，麦克风静音指示灯才点亮。

Classic 版只控制板载声卡的麦克风，无论它是否被指定为默认录音或通信设备。

两个版本中，都不会改变其他输入设备的静音状态。

## 硬件兼容性

**已验证的兼容机型**

- HP ZBook Studio x360 G5（`103C:844F`）
- HP ZBook 15 G5（`103C:842A`，感谢 @theodorthegreathe 提供 [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1) ）
- HP ProBook 430 G5（感谢 @Pierre2Grenoble 在 [HP 支持社区](https://h30434.www3.hp.com/t5/Business-Notebooks/F5-Mute-and-F8-Mic-Mute-LED-indicators-stop-working-after/m-p/9753592/highlight/true) 的回复）

如果您的键盘 Fn 功能区和下图相同，那么能够兼容的可能性很大。

<img src="assets/keyboardLayout.png" >

您也可以查看其他机型的 [GPIO 映射和兼容性说明](AGENTS.md#mute-led-mappings)。表内标有推测的 GPIO 映射，以及当前版本尚未适配的键盘布局。

两个版本都通过 Conexant 兼容的 LED 驱动接口识别声卡。程序优先使用原厂 MicTray 配置中的扬声器和麦克风 GPIO，两项均有效才采用，否则按音频子系统 ID 查表。遇到未知机型时，程序会尝试用 GPIO4 控制扬声器静音灯、用 GPIO5 控制麦克风静音灯。

如果找不到唯一的 LED 驱动接口，或经典版找不到声卡上唯一的活动录音端点，程序会弹窗报错并退出。如果您的设备无法使用，请在 [issue](https://github.com/sdzzps/ZBookMuteLeds/issues/new) 中附上声卡硬件 ID 和驱动版本。

## 启动和切换版本

1. 在 [GitHub Releases](https://github.com/sdzzps/ZBookMuteLeds/releases) 选择对应的 EXE，或[从源码构建](AGENTS.md#layout-and-build)。
2. 双击 EXE，程序会在后台运行。
3. 如需退出，您可以在任务管理器中结束程序，也可以在 EXE 所在目录的 PowerShell 中运行 `.\ZBookMuteLeds.exe --stop`。两个版本都能发送退出命令。如果您只下载了经典版，请在命令中使用 `ZBookMuteLeds.Classic.exe`。
4. 程序默认以普通用户权限运行，适用于大多数情况。如果前台应用以管理员身份运行，麦克风静音键可能无响应。如果您希望在这类应用中使用该键，请先退出程序，再右键单击 EXE，选择**以管理员身份运行**，并确认 Windows 提示。
5. 切换版本时，请先退出正在运行的版本，再启动另一个版本。如果程序是以管理员身份运行的，请以管理员身份打开 PowerShell，并在标准版 EXE 所在目录运行以下命令。

   ```powershell
   Start-Process .\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait
   ```

## 登录时自动启动

把选定的 EXE 放在固定目录。按 **Win + R**，输入 `shell:startup`，在打开的文件夹中为该 EXE 创建快捷方式。若要对所有用户启用，请改用 `shell:common startup`，并选用所有用户都能访问的 EXE。删除快捷方式即可取消自动启动。

如果您希望在登录时以管理员权限启动，请以管理员身份打开**任务计划程序**，选择**创建任务**。

1. 在**常规**选项卡中选用您的管理员账户，选择**只在用户登录时运行**，勾选**使用最高权限运行**。
2. 在**触发器**中添加该账户的**登录时**触发器。在**操作**中添加**启动程序**，选择对应版本的 EXE。
3. 在**设置**中取消勾选**如果任务运行时间超过以下时间，停止任务**。如果您希望使用电池时也能运行，请在**条件**中取消勾选仅使用交流电源时启动和切换到电池电源时停止的选项。
4. 保存任务。如果此前已在启动文件夹创建了本程序的快捷方式，请删除该快捷方式。
