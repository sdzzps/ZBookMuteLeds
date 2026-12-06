# ZBook Mute LEDs

[简体中文](README.zh-CN.md)

A small Windows utility that restores the speaker and microphone mute LEDs on the **HP ZBook Studio x360 G5**. The built-in microphone button toggles the actual Windows mute state of the built-in microphone. Standard F8 remains available for its usual use.

The utility uses Win32 Raw Input, Core Audio notifications, and the installed Conexant audio driver. It runs in the signed-in user's desktop session. While idle, it waits for events instead of polling audio state. Builds from the current source identify the microphone button by its scan-code sequence and toggle mute when the button is released. Ordinary keyboard input remains available to Windows.

## Run

- **Verified configuration** — HP ZBook Studio x360 G5, Windows 11 x64, Conexant ISST Audio with subsystem ID `103C:844F`, and the internal HP `HPQ8002` keyboard.
- **Start** — Double-click [ZBookMuteLeds.exe](release/ZBookMuteLeds.exe). It runs in the background and limits itself to one instance per Windows session.
- **Stop** — From the repository root, run `Start-Process .\release\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait` in PowerShell.

The included executable is unsigned. The program depends on a private Conexant LED-control interface. A different model or an audio-driver update may require retesting. Mute is controlled through the Windows audio endpoint.

## Start automatically at Windows sign-in

1. Keep `ZBookMuteLeds.exe` in a permanent folder. The startup shortcut will point to that copy.
2. Press **Win + R**, enter `shell:startup`, and press **Enter**. File Explorer opens the startup folder for your Windows account.
3. Right-click an empty area in that folder and choose **New → Shortcut**. Click **Browse**, select `ZBookMuteLeds.exe`, then click **Next** and **Finish**.
4. Sign out and sign back in. Open **Task Manager → Details** and look for `ZBookMuteLeds.exe` to confirm it is running.

For all users on this PC, open `shell:common startup` in step 2 and point the shortcut to a copy of the executable in a folder all intended users can access, such as a subfolder of `Program Files`.

To disable automatic startup, reopen the same startup folder and delete the shortcut.

## Build

From the repository root, run `build.cmd` on x64 Windows with the .NET Framework 4.x compiler installed. The build uses no external packages and writes `build/ZBookMuteLeds.exe`. The prebuilt executable's SHA-256 is in [release/SHA256SUMS.txt](release/SHA256SUMS.txt).

See [AGENTS.md](AGENTS.md) for the implementation, test procedure, and hardware compatibility details.
