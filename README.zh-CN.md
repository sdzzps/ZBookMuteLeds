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

- HP ZBook Studio x360 G5（`103C:844F`）是参考机型。
- HP ZBook 15 G5（`103C:842A`）由 @theodorthegreathe 报告并测试了其补丁。当前构建仍需在该机型上测试。[Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1)

如果您的键盘 Fn 功能区和下图相同，那么能够兼容的可能性很大。

<img src="assets/keyboardLayout.png" >

两个版本都在启动时通过本机提供的 Conexant 兼容 LED 驱动接口识别声卡。程序不限制声卡总线、编解码器 ID 或子系统厂商。目前的硬件测试覆盖 `14F1:20D0`。其他编解码器和主板仍需实测，确认驱动能接受 LED 控制请求，且两个静音灯均能正确响应。麦克风键需要设备 ID 为 `ACPI\HPQ8002` 的 HP 内置键盘。

如果找不到唯一的 LED 驱动接口，或经典版找不到声卡上唯一的活动录音端点，程序会弹窗报错并退出。如果您的设备无法使用，请在 [issue](https://github.com/sdzzps/ZBookMuteLeds/issues/new) 中附上声卡硬件 ID 和驱动版本。

## 启动和切换版本

1. 在 [GitHub Releases](https://github.com/sdzzps/ZBookMuteLeds/releases) 选择对应的 EXE，或[从源码构建](AGENTS.md#layout-and-build)。
2. 双击 EXE，程序会在后台运行。
3. 切换版本前，请先用 `--stop` 退出正在运行的版本，再启动另一个 EXE。两个版本都可以发送退出命令。例如，在标准版 EXE 所在的目录打开 PowerShell，运行以下命令。

   ```powershell
   Start-Process .\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait
   ```

   如果您只下载了 Classic 版，把命令里的文件名换成 `ZBookMuteLeds.Classic.exe` 即可。

## 登录时自动启动

把选定的 EXE 放在固定目录。按 **Win + R**，输入 `shell:startup`，在打开的文件夹中为该 EXE 创建快捷方式。若要对所有用户启用，请改用 `shell:common startup`，并选用所有用户都能访问的 EXE。删除快捷方式即可取消自动启动。
