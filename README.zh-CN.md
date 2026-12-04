# ZBook 静音指示灯

[English](README.md)

这是一个为 **HP ZBook Studio x360 G5** 编写的 Windows 小工具，用于恢复扬声器和麦克风的静音指示灯。按下内置键盘的麦克风图标键，会切换 Windows 中内置麦克风的实际静音状态。标准 F8 保留原用途。

程序利用 Windows Raw Input 识别惠普内置键盘发出的麦克风键扫描码，通过 Core Audio 订阅静音状态，再调用已安装的 Conexant 驱动同步指示灯。空闲时等待事件，普通打字无需等待程序处理。

## 使用

- **已验证的环境**为 HP ZBook Studio x360 G5、Windows 11 x64、子系统 ID 为 `103C:844F` 的 Conexant ISST Audio，以及内置 `HPQ8002` 键盘。
- **启动**时双击 [ZBookMuteLeds.exe](release/ZBookMuteLeds.exe)。程序在后台运行，每个 Windows 会话只保留一个实例。
- **退出**时在项目根目录打开 PowerShell，运行 `Start-Process .\release\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait`。
- **登录时启动**可把程序快捷方式放进 `shell:startup`。若要对所有用户启用，把程序放在所有目标用户都能访问的位置，例如 `Program Files` 下的子目录，再把快捷方式放进 `shell:common startup`。

随包提供的 EXE 未签名。灯控依赖 Conexant 的私有接口，更换机型或升级音频驱动后需重新验证。麦克风静音作用于 Windows 音频端点。

## 构建

在装有 .NET Framework 4.x 编译器的 Windows x64 上，从项目根目录运行 `build.cmd`。构建无需第三方包，产物位于 `build/ZBookMuteLeds.exe`。预编译文件的 SHA-256 见 [release/SHA256SUMS.txt](release/SHA256SUMS.txt)。

二次开发请参阅 [AGENTS.md](AGENTS.md)。
