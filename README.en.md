[中文](README.md) | [English](README.en.md)

# The Council — Compatibility Patch

A compatibility and performance patch for the PC version of **The Council**. It aims to improve frame-rate smoothness and input responsiveness, reduce unnecessary gamepad polling, and prevent a Chinese keyboard layout from interfering with gameplay.

**Chinese localization patch:** [TheCouncil-Chinese](https://github.com/OBLPlife/TheCouncil-Chinese)

## Install and Restore

1. Exit the game. Download `TheCouncil_compatibility_patch_v1.0.0_EN.exe` from [Releases](https://github.com/OBLPlife/TheCouncil-Compatibility-Patch/releases/latest).
2. Place the EXE in the game root folder, next to `The Council.exe`.
3. Double-click the EXE and select **Install**.
4. When installation is complete, launch the game normally.

To restore the game, exit it, run the same EXE again and select **Restore**.

Keep the patch EXE and the generated `CouncilTiming.state` file in the game folder so the patch can be restored later.

## Features

- **Frame-rate and timing optimization:** Requests 1 ms Windows timer resolution to improve frame pacing and overall smoothness. Actual results depend on the system and game scene.
- **Adaptive gamepad polling:** Reduces redundant gamepad queries in keyboard-and-mouse mode when no gamepad is connected, while continuing to monitor connected devices.
- **Improved input responsiveness:** Optimizes the keyboard-and-mouse input path without changing the game's original button thresholds, camera calculations or gamepad mappings.
- **Automatic English keyboard layout:** When The Council becomes the foreground window, the patch requests a switch from a Chinese keyboard layout to an English layout already installed in Windows. This uses focus-change notifications rather than continuous window polling.
- **Non-destructive installation:** Loads a native x64 DLL through a separate CPK overlay package. The patch does not modify the game executable, original CPK packages or `packagelist`.
- **One-click install and restore:** Supports repeat installation, SHA-256 integrity checks, mod-conflict detection and rollback if installation fails.

## Notes

- Automatic keyboard switching requires an English keyboard layout (ENG) to be installed in Windows. Other patch features can still be used if it is not installed.
- Performance improvements vary depending on hardware, Windows configuration and the game scene. No fixed FPS increase is guaranteed.
- If another mod has changed the same control-management script, the installer stops rather than overwrite that change.
- If you install another database overlay after this patch, remove the later overlay before restoring this patch.

## Build from Source

Requirements:

- Windows x64
- 64-bit Python 3.9 or later
- Visual Studio or Visual Studio Build Tools with MSVC x64
- Windows SDK, MSBuild and the Roslyn C# compiler
- .NET Framework 4.x

Run the following command in the directory containing `build.py`:

```powershell
python -B build.py --english
```

The installer is generated at:

```text
dist/TheCouncil_compatibility_patch_v1.0.0_EN.exe
```

The build script also prints SHA-256 hashes for the native DLL, merged Lua script and installer. It prefers MSVC 14.44.35207 and Windows SDK 10.0.26100.0, and can use other compatible installed versions.

Run the isolated installer tests:

```powershell
python -B verify.py --english
python -B verify_window.py --english
```

The tests cover installation, repeat installation, restoration, invalid directories, multiple copies and file-conflict protection. The window test requires an interactive Windows desktop. These tests do not require the game or its original assets.

## Source Files

- `timing.c`, `timing.lua`: Windows timer-resolution request and module lifecycle.
- `input.lua`: Adaptive gamepad polling.
- `keyboard.c`, `keyboard.lua`: Foreground-window monitoring and keyboard-layout switching.
- `Installer.cs`, `CouncilArchive.cs`: Local game archive parsing, CPK overlay generation and installation-record validation.
- `Shell.cs`, `PatchWindow.cs`, `app.manifest`: Installer UI, path validation, file transactions and rollback.
- `build.py`: Native DLL, Lua script and installer build.
- `verify.py`, `verify_window.py`: Isolated installer tests.

The source package does not include original game assets, save files or player configuration.

## License

The installer template and its adapted portions use the [PolyForm Noncommercial License 1.0.0](LICENSE).
