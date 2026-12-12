# Explorer View Sync

**Explorer View Sync** is a lightweight Windows 11 utility that automatically synchronizes File Explorer view modes from a parent folder to all of its child folders, in real time.

Set your preferred view (Extra Large Icons, Details, List, Tiles, and more) on a parent folder once, and every subfolder you open will use the same view, including icon size. No manual changes, no configuration.

## Tutorial

See the [tutorial presentation](Explorer-View-Sync-Tutorial.pdf) for a visual walkthrough.

## Features

- **Automatic parent-to-child sync** - the nearest parent folder's view rule is applied to every subfolder
- **All 8 view modes** - Extra Large Icons, Large Icons, Medium Icons, Small Icons, List, Details, Tiles, Content
- **Icon size preserved** - not just the mode, the exact icon size is applied
- **Silent background operation** - no window, no tray icon, no interruptions
- **Rules Manager** - launch the app again to view and manage saved rules
- **Persistent rules** - stored in `%AppData%\ExplorerViewSync\rules.tsv`, kept across restarts
- **Zero dependency** - built on .NET Framework 4, already included with Windows 11
- **Native Shell COM interop** - uses `IShellWindows` and `IFolderView2` for exact, reliable view control
- **Single instance** - only one copy runs at a time, minimal resource use

## Installation

1. Download **[ExplorerViewSync-Setup.exe](ExplorerViewSync-Setup.exe)** from this repository.
2. Run the setup. No Administrator permission is required; it installs to your user profile.
3. Start Menu and Desktop shortcuts are created automatically.
4. The utility starts silently with Windows and begins syncing immediately.

To uninstall, use Windows Settings like any standard application.

## How It Works

1. Open a parent folder in File Explorer and set your preferred view mode.
2. Explorer View Sync saves a rule for that folder automatically.
3. Open any subfolder; the parent's view is applied instantly.
4. Open Explorer tabs are monitored at roughly 220 ms intervals for real-time sync.

## Source Code

The full source code is available in this repository (`Program.cs`, `SyncEngine.cs`, `ShellExplorerInterop.cs`, `SetupProgram.cs`, `build.bat`) and as [ExplorerViewSync-Source.zip](ExplorerViewSync-Source.zip). Build with the built-in .NET Framework 4 compiler via `build.bat`. See [SKILL.md](SKILL.md) for architecture and build details.

## Requirements

- Windows 11
- .NET Framework 4 (included with Windows)

## License

MIT License. See [LICENSE](LICENSE).
