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

- The app registers keyboard Raw Input on a dedicated message thread. Only the extended `E0 01` scan code from the internal `ACPI\HPQ8002` keyboard can request a microphone toggle. Keep standard F8 and ordinary keyboard input available. Avoid synchronous keyboard hooks. Keep the input callback brief, and perform audio and driver work on the worker side.
- Both editions match the speaker endpoint to the codec selected by the LED driver interface. Standard uses the `eConsole` and `eCommunications` capture roles, deduplicates endpoint IDs, and rebinds when either role changes. The mic LED is on when there is at least one target and all targets are muted. Classic requires a single active capture endpoint matching the selected codec. It ignores changes to default roles and uses the board's current capture input. When a 3.5 mm headset shares the board's endpoint, Classic follows that endpoint.
- Mute callbacks and device or resume notifications wake the worker. Keep the healthy idle path event-driven, and release audio subscriptions before disposing of their COM objects.
- Both editions select a unique present Conexant LED interface by its interface class and reference string, resolve its owning PnP instance, and match Core Audio endpoints through their PnP parent. Selection is independent of the audio bus, codec ID, and subsystem vendor. Initial binding or synchronization failures go to the startup error dialog. After successful startup, transient failures use the worker's recovery loop.
- HP ZBook Studio x360 G5 (`103C:844F`) is the reference model. The contributor tested their patch on the HP ZBook 15 G5 (`103C:842A`). Testing this build on that machine is pending. [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1)
- Both editions first read the OEM MicTray settings under HKLM\SOFTWARE\Conexant\MicTray\HotKey. Check the 64-bit registry view first, then the 32-bit view. A valid pair in one view has distinct DWORD pin indices from 0 through 7, with PlaybackGPIO for the speaker LED and CaptureGPIO for the microphone LED. Otherwise select the pins using the subsystem ID of the device that owns the Conexant LED interface. The runtime table includes the confirmed and predicted Conexant mappings below. Unlisted or missing subsystem IDs use GPIO4 for the speaker-mute LED and GPIO5 for the microphone-mute LED. Realtek entries document their own driver behavior. Adding another platform requires verifying its codec, endpoint identity, keyboard scan code, and LED wiring. Retest after changing the audio driver.
- The app runs as a user-mode process in an interactive session. Both editions share the same session-scoped mutex and stop event, including the names used by the earlier release. Preserve the `--stop` and `--once` options. Keep keyboard events out of logs and avoid changing driver signing or system security settings.

## Mute LED mappings

**Confirmed** means both LED controls were observed on hardware or are specified by a Linux driver entry for that subsystem. The evidence column identifies which. Linux entries describe the codec mapping. Windows support still requires checking the Conexant LED interface, both physical LEDs, and the hotkey. **Predicted** means the mapping is inferred from related hardware and needs model-specific verification.

GPIO numbers below are pin indices. For example, `0 / 1` corresponds to Linux masks `0x01 / 0x02`, and `4 / 5` corresponds to `0x10 / 0x20`. Match the codec and full audio subsystem ID of the LED interface owner. The model name, keyboard ID, and F5/F8 labels alone are insufficient to determine the LED wiring. The ProBook 4x0 G4 models listed here use a different action-key layout, with mic mute on F10. [HP ProBook 4x0 G4 QuickSpecs][probook-g4-keys]

| HP model | Audio subsystem ID | Speaker / mic LED | Status | Evidence |
| --- | --- | --- | --- | --- |
| ZBook Studio x360 G5 | `103C:844F` | GPIO 4 / 5 | Confirmed | Both physical LEDs observed on Windows. [Linux Conexant driver][linux-conexant] agrees. |
| ZBook 15 G5 | `103C:842A` | GPIO 4 / 5 | Confirmed | Contributor reported LED sync with their patch. The current build still needs testing. [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1) |
| ZBook Studio G5 | `103C:8427` | GPIO 4 / 5 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ZBook Studio G4 | `103C:826B` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ZBook 15u G3 | `103C:814F` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 440 G5 | `103C:837B` | GPIO 0 / 1 | Confirmed | CX8200. [Linux upstream patch][probook-440-g5-patch] |
| ProBook 455 G5 | `103C:836E` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 470 G5 | `103C:837F` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 440 G4 | `103C:822E` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 450 G4 | `103C:8231` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| ProBook 640 G4 | `103C:83D3` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| ProBook 645 G4 | `103C:8402` | GPIO 0 / 1 | Confirmed | [Linux Conexant driver][linux-conexant] |
| EliteBook 840 G4 | `103C:828C` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| EliteBook 830 G5 | `103C:83B3` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| EliteBook 840 G5 | `103C:83B2` | GPIO 0 / 1 | Confirmed | Linux dock fixup applies the GPIO mapping. [Linux Conexant driver][linux-conexant] |
| ProBook 430 G8 | `103C:87DF` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux patch](https://lkml.indiana.edu/hypermail/linux/kernel/2411.3/07158.html) and [GPIO functions][realtek-gpio] |
| ProBook 650 G8 | `103C:8805` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux device table][realtek-g8] and [GPIO functions][realtek-gpio] |
| ProBook 440 G9 | `103C:89A4`, `103C:8AA0` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux device table][realtek-g9] and [GPIO functions][realtek-gpio] |
| ProBook 450 G9 | `103C:89A6`, `103C:8AA3` | GPIO 1 / 0 | Confirmed | Realtek ALC236 mapping. [Linux device table][realtek-g9] and [GPIO functions][realtek-gpio] |
| ProBook 440 G6 | `103C:8537` | Codec coefficient / VREF | Confirmed | Realtek ALC236, with a separate control for each LED. [Linux device table][realtek-g6] and [LED functions][realtek-vref] |
| ProBook 430 G5 | `103C:8377` | GPIO 0 / 1 | Predicted | CX8200 and Quanta X8B board family, as on the 440 G5. Confirm the exact subsystem on the reported laptop. [Hardware scan][probook-430-g5-scan] and [board index][quanta-x8b] |
| ProBook 450 G5 | `103C:837D` | GPIO 0 / 1 | Predicted | Same CX8200 as the 470 G5 and the same F5/F8 functions as the 430 G5. [Hardware scan][probook-450-g5-scan] and [QuickSpecs][probook-450-g5-keys] |
| ProBook 455 G5 | `103C:8370` | GPIO 0 / 1 | Predicted | Same model name and CX8200 as `836E`. [HP board list][hp-board-list] and [hardware scan][probook-455-g5-scan] |
| ProBook x360 440 G1 | `103C:84D8` | GPIO 0 / 1 | Predicted | CX8200 and `HPQ8002` in the hardware scan, with the same F5/F8 functions as the 440 G5. [Hardware scan][probook-x360-scan] and [QuickSpecs][probook-x360-keys] |
| ZBook 17 G5 | `103C:842D` | GPIO 4 / 5 | Predicted | Same `14F1:20D0` codec as the ZBook 15 G5. HP distributes one driver pack for both models. [Hardware scan][zbook-17-g5-scan] and [HP driver pack][zbook-15-17-pack] |
| ProBook 430 G4 | `103C:822C` | GPIO 0 / 1 | Predicted | Related to the same-generation 440 G4. [Hardware ID][probook-430-g4-id] and [family QuickSpecs][probook-g4-keys] |
| ProBook 470 G4 | `103C:8234` | GPIO 0 / 1 | Predicted | Related to the same-generation 450 G4. [Hardware ID][probook-470-g4-id] and [family QuickSpecs][probook-g4-keys] |
| ProBook 430 G6 | `103C:8536` | Codec coefficient / VREF candidate | Predicted | Same ALC236 and `HPQ8002` as the 440 G6. GPIO indices are unknown. [Hardware scan][probook-430-g6-scan] and [440 G6 LED functions][realtek-vref] |
| ProBook 450 G6 | `103C:8538` | Codec coefficient / VREF candidate | Predicted | Same ALC236 and `HPQ8002` as the 440 G6. GPIO indices are unknown. [Hardware scan][probook-450-g6-scan] and [440 G6 LED functions][realtek-vref] |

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
