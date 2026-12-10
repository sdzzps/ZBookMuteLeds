# Maintenance and development

## Layout and build

- `src/ZBookMuteLeds.cs` is the complete C# implementation. It targets x64 Windows and builds with the .NET Framework 4.x compiler.
- `build.cmd` compiles both editions with warnings treated as errors and requires no external packages. It writes `build/ZBookMuteLeds.exe` for Standard and `build/ZBookMuteLeds.Classic.exe` for Classic, using the `CLASSIC` compiler symbol for the latter. The executables are unsigned.
- `release/` contains the Standard and Classic executables and their SHA-256 checksums. Copy the updated EXEs from `build/` and refresh `SHA256SUMS.txt` when replacing release assets.
- Keep user-facing behavior and compatibility claims aligned in `README.md` and `README.zh-CN.md`.

## Writing Markdown

- Use the maintainer's Chinese and English READMEs as style references. Open with what the tool does and why it exists. Follow with the choices users need to make, the supported hardware, and the steps to run it.
- Explain features through practical choices. Use a compact comparison table when it helps readers choose, followed by short paragraphs that describe exactly what the key and LED do. Keep technical terms that help users choose or troubleshoot, such as Conexant, the 3.5 mm input, and hardware IDs. Put implementation, build, and test procedures in the developer documentation.
- Keep the two language versions aligned on behavior, support status, and terminology. Use 您 in Chinese user-facing text. In English, use plain sentences and direct guidance such as “Choose Classic if …”. Put contributor credit next to the relevant support entry and link the issue there.
- When editing existing Markdown, preserve the maintainer's wording and structure beyond the requested change. Treat the latest README edits as the style reference for new text.
- In the README hardware section, lead with the verified model list, show the Fn-key layout as a quick visual check, and link to the developer table for possible matches and the evidence behind them. Present launch, exit, and edition switching as user actions. Start with double-clicking the EXE and give the Task Manager and short `--stop` options before explaining administrator permissions.

## Input, audio, and hardware

- The app runs as a user-mode process in an interactive session. Keep standard F8 and ordinary keyboard input available. Keep Raw Input on its dedicated message thread, keep the callback brief, and do audio and driver work on the worker side. Avoid synchronous keyboard hooks. Keep keyboard events out of logs and avoid changing driver signing or system security settings.
- Mute callbacks and device or resume notifications wake the worker. Keep the healthy idle path event-driven, and release audio subscriptions before disposing of their COM objects.
- HP ZBook Studio x360 G5 (`103C:844F`) is the reference model. The contributor tested their patch on the HP ZBook 15 G5 (`103C:842A`). Testing this build on that machine is pending. [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1)
- Adding another platform requires verifying its codec, endpoint identity, keyboard scan code, and LED wiring. Retest after changing the audio driver.

### Device discovery and LED control

1. `Main()` uses the session-scoped `RunMutex` (`Local\ZBookMuteLeds.103C844F.Running`) and `StopEvent` (`Local\ZBookMuteLeds.103C844F.Stop`) for both editions. `Run(stop)` registers resume notifications and calls `BindMicKey()` before creating `AudioDevices` and `AudioBinding`. `--once` calls `Run(null)` for one LED synchronization. `--stop` signals the existing instance. Preserve these options and the shared object names.
2. `AudioBinding` calls `FindInterface()`, which uses the fixed Conexant interface class GUID `{a265f694-adb4-4205-a43c-19da17ef25e6}`. `GetInterfaceListSize()` and `GetInterfaceList()` call `CM_Get_Device_Interface_List_SizeW` and `CM_Get_Device_Interface_ListW` for present interfaces. `SelectLedInterface()` requires exactly one path ending in `\adragentinterface`. The ZBook 15 G5 patch in Issue #1 uses the same identifiers as the reference ZBook.
3. `ZBookLed.GetInterfaceOwner(path)` reads `DEVPKEY_Device_InstanceId` through `CM_Get_Device_Interface_PropertyW`. The resulting PnP instance ID identifies the device that owns the LED interface. `SelectMuteLedPins()` uses that ID for the subsystem fallback.
4. `SelectMuteLedPins()` calls `TryReadMicTrayPins()` on `HKLM\SOFTWARE\Conexant\MicTray\HotKey` in the 64-bit view, then the 32-bit view. `PlaybackGPIO` selects the speaker LED and `CaptureGPIO` selects the mic LED. A valid pair consists of distinct DWORD values from 0 through 7 in one registry view. The MicTray key is machine-wide, so its values can come from an earlier driver installation. If neither view provides a valid pair, use the owner instance's `SUBSYS_` token and the runtime mapping. A missing or unlisted subsystem uses speaker GPIO4 and mic GPIO5. `AudioBinding` stores the selected values as `speakerLedPin` and `micLedPin`.
5. After pin selection, `ZBookLed.FindCodec()` resolves the owner to a devnode via `CM_Locate_DevNodeW`. `ZBookLed.Open()` opens the interface path with `CreateFileW`. `OpenCodecEndpoint()` selects the speaker endpoint in both editions and the single active capture endpoint in Classic. `MatchesCodec()` checks that the endpoint's direct PnP parent is the LED interface owner. `GetEndpointInstanceId()` falls back to `SWD\MMDEVAPI\` plus the Core Audio endpoint ID if the instance property is unavailable. Standard calls `OpenDefaultCaptureEndpoints()` for `eConsole` and `eCommunications`, deduplicates matching IDs, and rebinds when either role changes. Classic follows the board's active capture endpoint, including a 3.5 mm headset when it shares that endpoint.
6. `OnRawMessage()` uses `IsInternalKeyboard()` to match `\\?\ACPI#HPQ8002#` and `IsMicKeyRelease()` to recognize `E0 01` followed by the qualifying F8 release. The worker consumes the event with `TakeMicKey()` and calls `AudioBinding.ToggleMicrophones()` on the bound Core Audio capture targets.
7. `AudioBinding.Sync()` reads the speaker mute state and uses `AreMicrophonesMuted()` for the mic LED. The mic LED is on when at least one capture target exists and all targets are muted. `SyncLed()` writes changes through `ZBookLed.Sync()`. The Conexant `DeviceIoControl` request `0x2207BC` sends two DWORDs, the level (1 for muted, 0 otherwise) followed by the GPIO pin.

Startup and audio-device or resume rebinding repeat the interface and GPIO lookup. The app keeps results in the active binding for the current process. Initial binding or synchronization failures go to the startup error dialog. After a successful start, transient failures use the worker's recovery loop.

If the fixed class GUID yields no interface on a reported device, a read-only probe can enumerate interface classes with `CM_Enumerate_Classes`, then inspect `DEVPKEY_DeviceInterface_ReferenceString` and PnP ownership on the returned interfaces. Verify the driver's LED command and physical output before treating a different interface with the same reference name as compatible.

## Mute LED mappings

**Confirmed** means both LED controls were observed on hardware or are specified by a Linux driver entry for that subsystem. The evidence column identifies which. Linux entries describe the codec mapping. Windows support still requires checking the Conexant LED interface, both physical LEDs, and the hotkey. **Predicted** means the mapping is inferred from related hardware and needs model-specific verification.

GPIO numbers below are pin indices. For example, `0 / 1` corresponds to Linux masks `0x01 / 0x02`, and `4 / 5` corresponds to `0x10 / 0x20`. Match the codec and full audio subsystem ID of the LED interface owner. The model name, keyboard ID, and F5/F8 labels alone are insufficient to determine the LED wiring.

| HP model | Audio subsystem ID | Speaker / mic LED | GPIO status | Evidence |
| --- | --- | --- | --- | --- |
| ZBook Studio x360 G5 | `103C:844F` | GPIO 4 / 5 | Confirmed | Both physical LEDs observed on Windows. [Linux Conexant driver][linux-conexant] agrees. |
| ZBook 15 G5 | `103C:842A` | GPIO 4 / 5 | Confirmed | Contributor reported LED sync with their patch. The current build still needs testing. [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1) |
| ZBook Studio G5 | `103C:8427` | GPIO 4 / 5 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ZBook Studio G4 | `103C:826B` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ZBook 15u G3 | `103C:814F` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 440 G5 | `103C:837B` | GPIO 0 / 1 | Confirmed | CX8200. [Linux upstream patch][probook-440-g5-patch] |
| ProBook 455 G5 | `103C:836E` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 470 G5 | `103C:837F` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 640 G4 | `103C:83D3` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| ProBook 645 G4 | `103C:8402` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| EliteBook 840 G4 | `103C:828C` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| EliteBook 830 G5 | `103C:83B3` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| EliteBook 840 G5 | `103C:83B2` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| ProBook 430 G5 | `103C:8377` | GPIO 0 / 1 | Predicted | CX8200 and Quanta X8B board family, as on the 440 G5. Confirm the exact subsystem on the reported laptop. [Hardware scan][probook-430-g5-scan] and [board index][quanta-x8b] |
| ProBook 450 G5 | `103C:837D` | GPIO 0 / 1 | Predicted | Same CX8200 as the 470 G5 and the same F5/F8 functions as the 430 G5. [Hardware scan][probook-450-g5-scan] and [QuickSpecs][probook-450-g5-keys] |
| ProBook 455 G5 | `103C:8370` | GPIO 0 / 1 | Predicted | Same model name and CX8200 as `836E`. [HP board list][hp-board-list] and [hardware scan][probook-455-g5-scan] |
| ProBook x360 440 G1 | `103C:84D8` | GPIO 0 / 1 | Predicted | CX8200 and `HPQ8002` in the hardware scan, with the same F5/F8 functions as the 440 G5. [Hardware scan][probook-x360-scan] and [QuickSpecs][probook-x360-keys] |
| ZBook 17 G5 | `103C:842D` | GPIO 4 / 5 | Predicted | Same `14F1:20D0` codec as the ZBook 15 G5. HP distributes one driver pack for both models. [Hardware scan][zbook-17-g5-scan] and [HP driver pack][zbook-15-17-pack] |

### ProBooks with F10 microphone mute

The current app expects the ZBook F8 microphone-mute sequence. The models below use an F10 microphone-mute layout and are marked **Not compatible** with the current app. The GPIO evidence describes speaker and microphone LED pins, which still need Windows verification. Raw Input for these keyboards has yet to be captured. [HP ProBook 4x0 G3 QuickSpecs][probook-g3-keys] · [HP ProBook 4x0 G4 QuickSpecs][probook-g4-keys]

| HP model | Audio subsystem ID | Speaker / mic LED | GPIO status | App compatibility | Evidence |
| --- | --- | --- | --- | --- | --- |
| ProBook 430 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 430 G4 mapping and [G3 QuickSpecs][probook-g3-keys]. |
| ProBook 430 G4 | `103C:822C` | GPIO 0 / 1 | Predicted | Not compatible | Same-generation 440 G4. [Hardware ID][probook-430-g4-id] |
| ProBook 440 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 440 G4 mapping and [G3 QuickSpecs][probook-g3-keys]. |
| ProBook 440 G4 | `103C:822E` | GPIO 0 / 1 | Confirmed | Not compatible | [Linux Conexant driver][linux-conexant] |
| ProBook 445 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 440 G4 mapping. The codec and pins remain unverified. |
| ProBook 450 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 450 G4 mapping and [G3 QuickSpecs][probook-g3-keys]. |
| ProBook 450 G4 | `103C:8231` | GPIO 0 / 1 | Confirmed | Not compatible | [Linux Conexant driver][linux-conexant] |
| ProBook 455 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 455 G5 mapping and [455 G3 QuickSpecs][probook-455-g3-keys]. |
| ProBook 455 G4 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 455 G5 mapping and [455 G4 QuickSpecs][probook-455-g4-keys]. |
| ProBook 470 G4 | `103C:8234` | GPIO 0 / 1 | Predicted | Not compatible | Same-generation 450 G4. [Hardware ID][probook-470-g4-id] |
| ProBook 640 G2 | `103C:80FD` | GPIO 0 / 1 | Confirmed | Not compatible | The dock quirk includes the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| ProBook 640 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | The 640 G2 and G4 share this mapping. [HP G3 audio driver][probook-64x-g3-audio] |
| ProBook 645 G2 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | The 640 G2 is covered by the same [HP audio package][probook-64x-g2-audio]. |
| ProBook 645 G3 | Unknown | GPIO 0 / 1 | Predicted | Not compatible | Nearby 645 G4 mapping. [HP G3 audio driver][probook-64x-g3-audio] |

### Realtek LED mappings

Windows LED control for the Realtek configurations below is **unsupported**. Both editions start by binding the Conexant LED interface and send its MicTray GPIO command. A Realtek audio device that exposes no compatible LED interface cannot complete that binding. The Linux mappings document the controls used by each configuration. Some ALC236 models use GPIO 1 / 0, while others use codec coefficients or VREF and need a different control path. Realtek endpoint selection through Windows Core Audio in Standard still requires a working Conexant LED interface.

| HP model | Audio subsystem ID | Speaker / mic LED control | Mapping status | Evidence |
| --- | --- | --- | --- | --- |
| ProBook 430 G8 | `103C:87DF` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux patch](https://lkml.indiana.edu/hypermail/linux/kernel/2411.3/07158.html) and [GPIO functions][realtek-gpio] |
| ProBook 650 G8 | `103C:8805` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux device table][realtek-g8] and [GPIO functions][realtek-gpio] |
| ProBook 440 G9 | `103C:89A4`, `103C:8AA0` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux device table][realtek-g9] and [GPIO functions][realtek-gpio] |
| ProBook 450 G9 | `103C:89A6`, `103C:8AA3` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux device table][realtek-g9] and [GPIO functions][realtek-gpio] |
| ProBook 440 G6 | `103C:8537` | Codec coefficient / VREF | Confirmed | Realtek ALC236, with a separate control for each LED. [Linux device table][realtek-g6] and [LED functions][realtek-vref] |
| ProBook 430 G6 | `103C:8536` | Codec coefficient / VREF candidate | Predicted | Same ALC236 and `HPQ8002` as the 440 G6. GPIO indices are unknown. [Hardware scan][probook-430-g6-scan] and [440 G6 LED functions][realtek-vref] |
| ProBook 450 G6 | `103C:8538` | Codec coefficient / VREF candidate | Predicted | Same ALC236 and `HPQ8002` as the 440 G6. GPIO indices are unknown. [Hardware scan][probook-450-g6-scan] and [440 G6 LED functions][realtek-vref] |

[probook-g3-keys]: https://static.bhphoto.com/lit_files/391137.pdf#page=16
[probook-455-g3-keys]: https://hp.it-shop.bg/uploaded/3/10/ProBook-455-G3-QS.pdf#page=7
[probook-455-g4-keys]: https://compbest.com.ua/content/files/hp-probook-455-g4-spec-40353230.pdf#page=7
[probook-64x-g2-audio]: https://support.hp.com/soar-attachment/880/col74435-ob-185336-1-ob-185336-1_sp80264_releasedoc.html
[probook-64x-g3-audio]: https://ftp.hp.com/pub/softpaq/sp136501-137000/sp136788.html

[linux-conexant]: https://gbmc.googlesource.com/linux/+/66817a9794263cd2a5dc4e99bf8e5fcc5ff7181e/sound/hda/codecs/conexant.c
[probook-440-g5-patch]: https://git.zx2c4.com/wireguard-linux/commit/sound/hda?id=191fe151eb85ff6cb24189fc88c970745497c057
[realtek-gpio]: https://github.com/torvalds/linux/blob/v6.12/sound/pci/hda/patch_realtek.c#L4224-L4249
[realtek-g8]: https://github.com/torvalds/linux/blob/v6.12/sound/pci/hda/patch_realtek.c#L9989-L10005
[realtek-g9]: https://github.com/torvalds/linux/blob/v6.12/sound/pci/hda/patch_realtek.c#L10039-L10067
[realtek-g6]: https://github.com/torvalds/linux/blob/v6.12/sound/pci/hda/patch_realtek.c#L9957-L9959
[realtek-vref]: https://github.com/torvalds/linux/blob/v6.12/sound/pci/hda/patch_realtek.c#L4510-L4525
[probook-430-g5-scan]: https://www.driveridentifier.com/scan/hp-probook-430-g5-2sy09eaabe-driver/desktop/CCC332C079DD4C15B3BD544F3EE0E563
[quanta-x8b]: https://hanizet.com/board/quanta-x8b/
[probook-450-g5-scan]: https://www.driveridentifier.com/scan/hp-probook-450-g5-driver/desktop/D3B0E314C1334588BF653D9CC865D2BF
[probook-450-g5-keys]: https://hp.it-shop.bg/uploaded/5/6/ProBook-450-G5-QS.pdf#page=7
[hp-board-list]: https://connect.admin.hp.com/static/HPConnectUserGuide.pdf#page=47
[probook-455-g5-scan]: https://www.driveridentifier.com/scan/hp-probook-455-g5-driver/desktop/577FB6E1431A40F9A6E5832D93788F54
[probook-x360-scan]: https://www.driveridentifier.com/scan/hp-probook-x360-440-g1-4lt43etabu-driver/desktop/2D087F25C6CE4CB78E442A567A5FB5B8
[probook-x360-keys]: https://gc3.de/files/quickspecs/qs_x360440G1.pdf#page=9
[zbook-17-g5-scan]: https://www.driveridentifier.com/scan/hp-zbook-17-g5-driver/desktop/89C7E936FC2A413C8BB9363327297F97
[zbook-15-17-pack]: https://ftp.hp.com/pub/softpaq/sp103501-104000/sp103584.html
[probook-430-g4-id]: https://driverpack.io/en/laptops/hp/probook-430-g4/sound
[probook-470-g4-id]: https://www.driveridentifier.com/scan/conexant-isst-audio-driver/driver-detail/1182BD6629ED424A96419E474D7E97FE/4342469/4606bec6cbfe87936c52a717c63a4845/869807033/INTELAUDIO-FUNC_01%26VEN_14F1%26DEV_2008%26SUBSYS_103C8234
[probook-g4-keys]: https://hp.it-shop.bg/uploaded/7/3/ProBook-430-440-450-470-G4-QS.pdf#page=18
[probook-430-g6-scan]: https://www.driveridentifier.com/scan/hp-probook-430-g6-driver/desktop/A3FE3574741A4EAA812BCD97EEFFD7F4
[probook-450-g6-scan]: https://www.driveridentifier.com/scan/hp-probook-450-g6-4sz43av-driver/desktop/A9F37248B0E446A2AE875465FF242195

## Verification

1. Run `build.cmd`. On supported hardware, run the built EXE with `--once` and verify that it exits successfully after synchronizing the LEDs.
2. Run the app in the background. Press the speaker-mute and microphone buttons twice each. Check both the Windows audio state and the physical LEDs. Type normally in another app and confirm ordinary input and standard F8 still work.
3. Start a second copy or the other edition in the same session and confirm it exits. Send `--stop` from either edition and confirm the background process exits. Restart once more.
4. For changes to audio recovery, also test real sleep and resume, temporary endpoint removal, and recovery after a planned Windows Audio restart. Record the exact hardware and driver version. Mark any checks that were not run.
5. For changes to microphone targeting, test Standard with both roles on one input, the roles on two separate inputs, and a role change while running. Verify the LED for mixed mute states and check that a third input is unaffected. In Classic, select an external input as Windows default and verify that the key and LED follow the board input and that the external input keeps its mute state. Repeat Classic checks on both supported boards.

The previous shipped build passed the normal hotkey, LED, typing, and start/stop checks on the ZBook Studio x360 G5. With automatic binding, both editions passed `--once` on that model with Conexant driver `9.0.278.150`. A read-only check resolved both board endpoints, and both builds exited when the installed instance was running. Cross-edition `--stop`, physical key and LED observation, external microphone routing, sleep and resume, Windows Audio restart, driver upgrades, and hardware checks on the ZBook 15 G5 remain unverified for these builds.
