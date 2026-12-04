# ZBook Mute LEDs

[简体中文](README.zh-CN.md)

A small Windows utility that restores the speaker and microphone mute LEDs on the **HP ZBook Studio x360 G5**. The built-in microphone button toggles the actual Windows mute state of the built-in microphone. Standard F8 remains available for its usual use.

The utility uses Win32 Raw Input, Core Audio notifications, and the installed Conexant audio driver. It runs in the signed-in user's desktop session. While idle, it waits for events instead of polling audio state. The input handler checks the HP microphone scan code from the built-in keyboard and does not block ordinary key events.

## Run

- **Verified configuration** — HP ZBook Studio x360 G5, Windows 11 x64, Conexant ISST Audio with subsystem ID `103C:844F`, and the internal HP `HPQ8002` keyboard.
- **Start** — Double-click [ZBookMuteLeds.exe](release/ZBookMuteLeds.exe). It runs in the background and limits itself to one instance per Windows session.
- **Stop** — From the repository root, run `Start-Process .\release\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait` in PowerShell.
- **Start at sign-in** — Put a shortcut to the executable in `shell:startup` for one user, or `shell:common startup` for all users. For a shared installation, place the executable in a location accessible to all intended users, such as a subfolder of `Program Files`.

The included executable is unsigned. The program depends on a private Conexant LED-control interface. A different model or an audio-driver update may require retesting. Mute is controlled through the Windows audio endpoint.

## Build

From the repository root, run `build.cmd` on x64 Windows with the .NET Framework 4.x compiler installed. The build uses no external packages and writes `build/ZBookMuteLeds.exe`. The prebuilt executable's SHA-256 is in [release/SHA256SUMS.txt](release/SHA256SUMS.txt).

See [AGENTS.md](AGENTS.md) for the implementation, test procedure, and hardware compatibility details.
