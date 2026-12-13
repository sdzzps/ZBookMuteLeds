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

**Verified compatible models:**

- HP ZBook Studio x360 G5 (`103C:844F`) 
- HP ZBook 15 G5 (`103C:842A`) （Thanks @theodorthegreathe in [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1)）
- HP ProBook 430 G5 (Thanks @Pierre2Grenoble for their reply on the [HP Support Community](https://h30434.www3.hp.com/t5/Business-Notebooks/F5-Mute-and-F8-Mic-Mute-LED-indicators-stop-working-after/m-p/9753592/highlight/true))

If your keyboard Fn area layout looks like the image below, this tool is very likely to be compatible. 

<img src="assets/keyboardLayout.png" >

The [hardware table](AGENTS.md#mute-led-mappings) lists GPIO mappings and compatibility notes for other models. It identifies which mappings are predictions and which keyboard layouts the current app does not support.

Both editions find the audio device through its Conexant-compatible LED driver interface. They use the speaker and microphone GPIO settings from the original MicTray installation when both values are valid. Otherwise they look up the audio subsystem ID. Unknown models use GPIO4 for the speaker LED and GPIO5 for the microphone LED as a fallback.

If the LED driver interface is missing or ambiguous, or Classic cannot find a unique active input on the codec, the app displays an error and exits. If your hardware does not work, please include the audio hardware ID and driver version in an [issue](https://github.com/sdzzps/ZBookMuteLeds/issues/new).

## Run and switch editions

1. Choose the EXE for your edition in [GitHub Releases](https://github.com/sdzzps/ZBookMuteLeds/releases), or [build it from source](AGENTS.md#layout-and-build).
2. Double-click the EXE to run it in the background.
3. Use Task Manager to exit the program if needed. You can also use the command `.\ZBookMuteLeds.exe --stop`. Either edition can send the stop command. If you only downloaded Classic, use `ZBookMuteLeds.Classic.exe` in the command.
4. This program launches with normal user permissions by default, and this works for most cases. However, if the foreground app is running as administrator, the microphone hotkey may fail to respond. To use it with elevated apps, please run it as administrator (exit the running one, then right-click the EXE, choose **Run as administrator**, and approve the Windows prompt).
5. To switch editions, exit the running one, then launch the other. If the running copy is elevated, open PowerShell as administrator. Run the following from the folder that contains the Standard EXE.

   ```powershell
   Start-Process .\ZBookMuteLeds.exe -ArgumentList '--stop' -Wait
   ```

## Start at sign-in

Keep your chosen EXE in a permanent folder. Press **Win + R**, enter `shell:startup`, and create a shortcut to that EXE in the folder that opens. For all users, use `shell:common startup` and choose an EXE that all users can access. Delete the shortcut to turn off automatic startup.

To start the utility with administrator permissions at sign-in, open **Task Scheduler** as administrator and choose **Create Task**.

1. On **General**, select your administrator account, **Run only when user is logged on**, and **Run with highest privileges**.
2. On **Triggers**, add **At log on** for that account. On **Actions**, add **Start a program** and browse to your chosen EXE.
3. On **Settings**, clear **Stop the task if it runs longer than**. To start on battery power, also clear **Start the task only if the computer is on AC power** and **Stop if the computer switches to battery power** on **Conditions**.
4. Save the task and remove any existing Startup folder shortcut for the utility.
