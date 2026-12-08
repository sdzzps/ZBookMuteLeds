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

## Input, audio, and hardware

- The app registers keyboard Raw Input on a dedicated message thread. Only the extended `E0 01` scan code from the internal `ACPI\HPQ8002` keyboard can request a microphone toggle. Keep standard F8 and ordinary keyboard input available. Avoid synchronous keyboard hooks. Keep the input callback brief, and perform audio and driver work on the worker side.
- Both editions match the speaker endpoint to the codec selected by the LED driver interface. Standard uses the `eConsole` and `eCommunications` capture roles, deduplicates endpoint IDs, and rebinds when either role changes. The mic LED is on when there is at least one target and all targets are muted. Classic requires a single active capture endpoint matching the selected codec. It ignores changes to default roles and uses the board's current capture input. When a 3.5 mm headset shares the board's endpoint, Classic follows that endpoint.
- Mute callbacks and device or resume notifications wake the worker. Keep the healthy idle path event-driven, and release audio subscriptions before disposing of their COM objects.
- Both editions select a unique present Conexant LED interface by its interface class and reference string, resolve its owning PnP instance, and match Core Audio endpoints through their PnP parent. Selection is independent of the audio bus, codec ID, and subsystem vendor. Initial binding or synchronization failures go to the startup error dialog. After successful startup, transient failures use the worker's recovery loop.
- HP ZBook Studio x360 G5 (`103C:844F`) is the reference model. The contributor tested their patch on the HP ZBook 15 G5 (`103C:842A`). Testing this build on that machine is pending. [Issue #1](https://github.com/sdzzps/ZBookMuteLeds/issues/1)
- GPIO4 drives the speaker-mute LED and GPIO5 drives the microphone-mute LED through the existing driver. The private driver request is scoped to these LED pins. Adding another platform requires verifying its codec, endpoint identity, keyboard scan code, and LED wiring. Retest after changing the audio driver.
- The app runs as a user-mode process in an interactive session. Both editions share the same session-scoped mutex and stop event, including the names used by the earlier release. Preserve the `--stop` and `--once` options. Keep keyboard events out of logs and avoid changing driver signing or system security settings.

## Verification

1. Run `build.cmd`. On supported hardware, run the built EXE with `--once` and verify that it exits successfully after synchronizing the LEDs.
2. Run the app in the background. Press the speaker-mute and microphone buttons twice each. Check both the Windows audio state and the physical LEDs. Type normally in another app and confirm ordinary input and standard F8 still work.
3. Start a second copy or the other edition in the same session and confirm it exits. Send `--stop` from either edition and confirm the background process exits. Restart once more.
4. For changes to audio recovery, also test real sleep and resume, temporary endpoint removal, and recovery after a planned Windows Audio restart. Record the exact hardware and driver version. Mark any checks that were not run.
5. For changes to microphone targeting, test Standard with both roles on one input, the roles on two separate inputs, and a role change while running. Verify the LED for mixed mute states and check that a third input is unaffected. In Classic, select an external input as Windows default and verify that the key and LED follow the board input and that the external input keeps its mute state. Repeat Classic checks on both supported boards.

The previous shipped build passed the normal hotkey, LED, typing, and start/stop checks on the ZBook Studio x360 G5. With automatic binding, both editions passed `--once` on that model with Conexant driver `9.0.278.150`. A read-only check resolved both board endpoints, and both builds exited when the installed instance was running. Cross-edition `--stop`, physical key and LED observation, external microphone routing, sleep and resume, Windows Audio restart, driver upgrades, and hardware checks on the ZBook 15 G5 remain unverified for these builds.
