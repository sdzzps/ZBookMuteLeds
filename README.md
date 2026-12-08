# ZBook Mute LEDs

[简体中文](README.zh-CN.md)

A small Windows utility that restores the speaker and microphone mute Fn buttons and LEDs on certain models of HP ZBook laptops. 

<h3 align="center">
<img src="assets/muteKeys.png" width="400" >
<br>
</h3>

HP’s original driver stopped working on some versions of Windows 11. This tool restores those functions by capturing keyboard inputs and using the original API. It is lightweight and uses minimal resource. 

## Choose an edition

Starting from v0.1.0., this tool comes in two editions. The only difference is what the microphone mute button (F8) controls. 

| Edition | What the microphone key controls | Notes |
| --- | --- | --- |
| **Standard** · `ZBookMuteLeds.exe` | The Windows default recording and communications inputs | It behaves much like the original driver. Choose Standard version if you want F8 button to control internal and external microphones. |
| **Classic** · `ZBookMuteLeds.Classic.exe` | The built-in microphone input. | At startup, Classic finds the input attached to the audio device that exposes the LED interface. Choose Classic version if you only want F8 button to control the internal microphone and 3.5 mm input. |

Windows allows designating the default recording input and the default communications input separately. In the Standard edition, if at least one input is unmuted, pressing the key mutes both. If both inputs are muted, pressing it unmutes both. When both Windows defaults select the same input, the key toggles it once. The microphone mute light is on when and only when both default inputs are muted. 

In the Classic edition, the button only controls the internal microphone input, regardless of it being the default input or not. 

Both editions leave other inputs alone.

## Hardware compatibility

- HP ZBook Studio x360 G5 (`103C:844F`) is the reference model.
- HP ZBook 15 G5 (`103C:842A`) was reported by @theodorthegreathe, who tested their patch. This build still needs testing on that model. [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1)

If your keyboard Fn area layout looks like the image below, this tool is very likely to be compatible. 

<img src="assets/keyboardLayout.png" >

Both editions detect the audio device locally at startup through its Conexant-compatible LED driver interface. The audio bus, codec ID, and subsystem vendor are unrestricted. Hardware testing so far covers `14F1:20D0`. Other codecs and boards still need testing to verify that their drivers accept the LED commands and that both LEDs respond correctly. The microphone key requires the internal HP keyboard identified as `ACPI\HPQ8002`.

If the LED driver interface is missing or ambiguous, or Classic cannot find a unique active input on the codec, the app displays an error and exits. If your hardware does not work, please include the audio hardware ID and driver version in an [issue](https://github.com/sdzzps/ZBookMuteLeds/issues/new).

## Run and switch editions

1. Choose the EXE for your edition in [GitHub Releases](https://github.com/sdzzps/ZBookMuteLeds/releases), or [build it from source](AGENTS.md#layout-and-build).
2. Double-click the EXE to run it in the background.
3. To switch editions, exit the running one with `--stop`, then launch the other EXE. Either edition can send the stop command. For example, in PowerShell from the folder that contains the Standard EXE:

   ```powershell
   Start-Process .\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait
   ```

   If you only downloaded Classic, use `ZBookMuteLeds.Classic.exe` in the command.

## Start at sign-in

Keep your chosen EXE in a permanent folder. Press **Win + R**, enter `shell:startup`, and create a shortcut to that EXE in the folder that opens. For all users, use `shell:common startup` and choose an EXE that all users can access. Delete the shortcut to turn off automatic startup.
