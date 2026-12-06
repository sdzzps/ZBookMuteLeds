# ZBook 静音指示灯

[English](README.md)

这是一个为 **HP ZBook Studio x360 G5** 编写的 Windows 小工具，用于恢复扬声器和麦克风的静音指示灯。按内置键盘的麦克风图标键，会切换 Windows 中内置麦克风的实际静音状态。标准 F8 保留原用途。

程序通过 Windows Raw Input 接收键盘事件，通过 Core Audio 订阅静音状态，再调用已安装的 Conexant 驱动同步指示灯。用当前源码构建的版本通过扫描码序列识别麦克风图标键，在松开该键时切换静音。空闲时等待事件，普通打字无需等待程序处理。

## 使用

- **已验证的环境**为 HP ZBook Studio x360 G5、Windows 11 x64、子系统 ID 为 `103C:844F` 的 Conexant ISST Audio，以及内置 `HPQ8002` 键盘。
- **启动**时双击 [ZBookMuteLeds.exe](release/ZBookMuteLeds.exe)。程序在后台运行，每个 Windows 会话只保留一个实例。
- **退出**时在项目根目录打开 PowerShell，运行 `Start-Process .\release\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait`。

随包提供的 EXE 未签名。灯控依赖 Conexant 的私有接口，更换机型或升级音频驱动后需重新验证。麦克风静音作用于 Windows 音频端点。

## 设置开机自启动

程序会在您登录 Windows 后自动在后台运行。

1. 将 `ZBookMuteLeds.exe` 放在一个固定的文件夹中。启动快捷方式会指向这份文件。
2. 按 **Win + R** 打开「运行」，输入 `shell:startup` 并按 **Enter**。文件资源管理器会打开当前 Windows 用户的启动文件夹。
3. 在启动文件夹空白处右键单击，选择 **新建 → 快捷方式**。点击 **浏览**，选中 `ZBookMuteLeds.exe`，然后点击 **下一步 → 完成**。
4. 注销并重新登录 Windows。在 **任务管理器 → 详细信息** 中找到 `ZBookMuteLeds.exe`，即可确认程序已启动。

如果要为这台电脑上的所有用户启用，请在第 2 步输入 `shell:common startup`，并将快捷方式指向所有目标用户都能访问的程序文件，例如 `Program Files` 下的子文件夹中的 EXE。

如需取消自动启动，重新打开同一个启动文件夹并删除快捷方式。

## 构建

在装有 .NET Framework 4.x 编译器的 Windows x64 上，从项目根目录运行 `build.cmd`。构建无需第三方包，产物位于 `build/ZBookMuteLeds.exe`。预编译文件的 SHA-256 见 [release/SHA256SUMS.txt](release/SHA256SUMS.txt)。

二次开发请参阅 [AGENTS.md](AGENTS.md)。
