@echo off
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0ExplorerViewSync.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "%~dp0ShellExplorerInterop.cs" "%~dp0SyncEngine.cs" "%~dp0Program.cs"
if %errorlevel% neq 0 (
    echo App build failed with error %errorlevel%
    exit /b %errorlevel%
)

"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0ExplorerViewSync-Setup.exe" /resource:"%~dp0ExplorerViewSync.exe",ExplorerViewSync.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "%~dp0SetupProgram.cs"
if %errorlevel% equ 0 (
    echo Build succeeded: %~dp0ExplorerViewSync-Setup.exe
) else (
    echo Setup build failed with error %errorlevel%
)
