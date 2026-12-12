---
name: explorer-view-sync
description: >-
  Build, customize, package, and verify the Windows 11 Explorer View Sync
  utility (silent background parent-to-child File Explorer view syncing via
  IShellWindows and IFolderView2 COM interop, plus a standalone GUI Setup
  Installer). Use this skill when the user asks to modify, rebuild, rebrand,
  troubleshoot, or recreate the ExplorerViewSync Windows 11 app or installer.
---

# Explorer View Sync (Windows 11)

This skill guides building, customizing, and packaging **Explorer View Sync** — a lightweight, zero-dependency .NET Framework 4 Windows utility that automatically syncs Windows 11 File Explorer view modes (Extra Large Icons, Large Icons, Medium Icons, Small Icons, List, Details, Tiles, Content) from any mother/parent folder to all of its child/subfolders in real time.

## Architecture Overview

| File | Responsibility |
| :--- | :--- |
| `ShellExplorerInterop.cs` | Enumerates open Windows 11 File Explorer windows and tabs via `ShellWindows` COM (`CLSID {9BA05972-F6A8-11CF-A442-00A0C90A8F39}`), queries `IServiceProvider` -> `IShellBrowser` -> `QueryActiveShellView` -> `IFolderView2`, and reads/writes view settings with `GetViewModeAndIconSize` / `SetViewModeAndIconSize`. Uses each tab's `IShellBrowser.GetWindow()` HWND as the unique per-tab key. |
| `SyncEngine.cs` | Polls open tabs (~220ms). When a tab stays on the same path and its view changes, saves a rule for that mother folder and clears older descendant rules. When a tab navigates to a child folder, finds the nearest ancestor rule and applies it. Persists rules to `%AppData%\ExplorerViewSync\rules.tsv`. |
| `Program.cs` | Silent background host (no system tray icon). Uses a single-instance `Mutex` and a named `EventWaitHandle` (`Global\ExplorerViewSync_ShowUI_Event`). Launching with `--background` starts invisibly; launching normally opens the `RulesForm` manager window (or signals the running instance to show it). |
| `SetupProgram.cs` | Standalone WinForms Setup Wizard with `ExplorerViewSync.exe` embedded as a manifest resource. Installs to `%LocalAppData%\Programs\ExplorerViewSync`, creates Start Menu/Desktop shortcuts, configures silent Windows Startup (`--background`), and registers standard Windows Settings uninstall (`Uninstall.exe /uninstall`). |
| `app.ico` / `app.png` | Multi-resolution Windows icon (`16, 32, 48, 64, 128, 256` px PNG frames) embedded via `/win32icon:app.ico`. |
| `build.bat` | Compiles both `ExplorerViewSync.exe` and `ExplorerViewSync-Setup.exe` using built-in `csc.exe`. |

## Compiler & Language Constraints

- Compiles with the built-in Windows .NET Framework 4 compiler:
  `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`
- **Important**: `csc.exe` in .NET Framework 4.0 uses **C# 5.0 syntax**. Do NOT use C# 6+ features (`?.`, `out var`, pattern matching `is Type x`, auto-property initializers).

## Build Procedure

1. **Optional — Update App Icon from PNG**:
   Convert a source PNG into a multi-size ICO (`16, 32, 48, 64, 128, 256` px) saved as `app.ico` in the project directory.

2. **Compile App & Standalone Setup Installer**:
   Run `build.bat` or execute:
   ```powershell
   & "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /win32icon:"app.ico" /out:"ExplorerViewSync.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "ShellExplorerInterop.cs" "SyncEngine.cs" "Program.cs"

   & "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /win32icon:"app.ico" /out:"ExplorerViewSync-Setup.exe" /resource:"ExplorerViewSync.exe",ExplorerViewSync.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "SetupProgram.cs"
   ```

3. **Package Source Code ZIP (if requested)**:
   ```powershell
   Compress-Archive -Path Program.cs,SyncEngine.cs,ShellExplorerInterop.cs,SetupProgram.cs,build.bat,app.ico,app.png,README.md -DestinationPath ExplorerViewSync-Source.zip -Force
   ```

## Validation Steps

1. **Verify Embedded Payload in Setup EXE**:
   ```powershell
   [System.Reflection.Assembly]::LoadFile((Resolve-Path "ExplorerViewSync-Setup.exe").Path).GetManifestResourceNames()
   ```
   Confirm `ExplorerViewSync.exe` is listed.

2. **Verify Live Shell COM Interop (outside sandbox)**:
   Connecting to the desktop `ShellWindows` COM server returns `E_ACCESSDENIED (0x80070005)` inside an isolated AppContainer sandbox. Run live COM verification outside the sandbox to confirm open Explorer tabs, paths, and `(ViewMode, IconSize)` are detected accurately.

3. **Verify Silent Behavior**:
   - Confirm `ExplorerViewSync.exe --background` starts with no visible window and no tray icon.
   - Confirm running `ExplorerViewSync.exe` (without `--background`) while already active brings up the `RulesForm` window.
