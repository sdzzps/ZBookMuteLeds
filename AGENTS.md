# Maintenance and development

## Layout and build

- `src/ZBookMuteLeds.cs` is the complete C# implementation. It targets x64 Windows and builds with the .NET Framework 4.x compiler.
- `build.cmd` compiles the source with warnings treated as errors. It writes to `build/` and leaves the shipped binary alone.
- `release/` contains a prebuilt, manually tested executable and its SHA-256 checksum. Update both when replacing the shipped binary.
- Keep user-facing behavior and compatibility claims aligned in `README.md` and `README.zh-CN.md`.

## Input, audio, and hardware

- The app registers keyboard Raw Input on a dedicated message thread. Only the extended `E0 01` scan code from the internal `ACPI\HPQ8002` keyboard can request a microphone toggle. Keep standard F8 and ordinary keyboard input available. Avoid synchronous keyboard hooks. Keep the input callback brief, and perform audio and driver work on the worker side.
- Core Audio enumerates active endpoints and matches the Conexant codec by hardware ID. Mute callbacks and device or resume notifications wake the worker. Keep the healthy idle path event-driven, and release audio subscriptions before disposing of their COM objects.
- The current board uses Conexant ISST Audio subsystem `103C:844F`. GPIO4 drives the speaker-mute LED and GPIO5 drives the microphone-mute LED through the existing driver. The private driver request is scoped to these LED pins. Adding another platform requires verifying its codec, endpoint identity, keyboard scan code, and LED wiring.
- The app runs as a user-mode process in an interactive session. Preserve single-instance behavior and the `--stop` and `--once` options. Keep keyboard events out of logs and avoid changing driver signing or system security settings.

## Verification

1. Run `build.cmd`. On supported hardware, run the built EXE with `--once` and verify that it exits successfully after synchronizing the LEDs.
2. Run the app in the background. Press the speaker-mute and microphone buttons twice each. Check both the Windows audio state and the physical LEDs. Type normally in another app and confirm ordinary input and standard F8 still work.
3. Start a second copy in the same session and confirm it exits. Send `--stop` and confirm the background process exits. Restart once more.
4. For changes to audio recovery, also test real sleep and resume, temporary endpoint removal, and recovery after a planned Windows Audio restart. Record the exact hardware and driver version. Mark any checks that were not run.

The shipped build passed the normal hotkey, LED, typing, and start/stop checks on the target ZBook. Sleep and resume, Windows Audio restart, and driver upgrades have not been tested on this build.
