using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ExplorerViewSyncSetup
{
    internal static class InstallerCore
    {
        public const string AppName = "Explorer View Sync";
        public const string AppVersion = "1.0.0";
        public const string ExeName = "ExplorerViewSync.exe";
        public const string SetupExeName = "ExplorerViewSync-Setup.exe";
        public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ExplorerViewSync";

        public static string GetInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "ExplorerViewSync");
        }

        public static string GetInstalledExePath()
        {
            return Path.Combine(GetInstallDir(), ExeName);
        }

        public static bool IsInstalled()
        {
            return File.Exists(GetInstalledExePath());
        }

        public static void StopRunningApp()
        {
            try
            {
                foreach (var proc in Process.GetProcessesByName("ExplorerViewSync"))
                {
                    try
                    {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static void Install(bool startWithWindows, bool createDesktopShortcut, bool launchAfter)
        {
            StopRunningApp();

            string installDir = GetInstallDir();
            Directory.CreateDirectory(installDir);

            string targetExe = Path.Combine(installDir, ExeName);
            string targetUninstaller = Path.Combine(installDir, "Uninstall.exe");

            // Extract embedded ExplorerViewSync.exe
            using (Stream resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ExeName))
            {
                if (resStream == null)
                    throw new InvalidOperationException("Embedded payload '" + ExeName + "' was not found.");

                using (FileStream fs = new FileStream(targetExe, FileMode.Create, FileAccess.Write))
                {
                    resStream.CopyTo(fs);
                }
            }

            // Copy setup executable as Uninstall.exe (if not already running from targetUninstaller)
            string currentExe = Application.ExecutablePath;
            if (!string.Equals(currentExe, targetUninstaller, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(currentExe, targetUninstaller, true);
            }

            // Start Menu shortcut
            string startMenuDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Start Menu\Programs");
            Directory.CreateDirectory(startMenuDir);
            CreateShortcut(Path.Combine(startMenuDir, AppName + ".lnk"), targetExe, installDir, "Sync Windows 11 File Explorer mother folder view to child folders");

            // Desktop shortcut
            if (createDesktopShortcut)
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktopDir, AppName + ".lnk"), targetExe, installDir, "Sync Windows 11 File Explorer mother folder view to child folders");
            }

            // Start with Windows (silent background mode)
            using (var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (runKey != null)
                {
                    if (startWithWindows)
                        runKey.SetValue("ExplorerViewSync", "\"" + targetExe + "\" --background");
                    else
                        runKey.DeleteValue("ExplorerViewSync", false);
                }
            }

            // Register in Windows Settings -> Installed Apps
            using (var uninstKey = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
            {
                if (uninstKey != null)
                {
                    uninstKey.SetValue("DisplayName", AppName);
                    uninstKey.SetValue("DisplayVersion", AppVersion);
                    uninstKey.SetValue("Publisher", "ExplorerViewSync");
                    uninstKey.SetValue("InstallLocation", installDir);
                    uninstKey.SetValue("DisplayIcon", targetExe);
                    uninstKey.SetValue("UninstallString", "\"" + targetUninstaller + "\" /uninstall");
                    uninstKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    uninstKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    uninstKey.SetValue("EstimatedSize", 100, RegistryValueKind.DWord);
                }
            }

            if (launchAfter)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = targetExe,
                    Arguments = "--background",
                    WorkingDirectory = installDir,
                    UseShellExecute = true
                });
            }
        }

        public static void Uninstall()
        {
            StopRunningApp();

            // Remove Startup entry
            try
            {
                using (var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (runKey != null) runKey.DeleteValue("ExplorerViewSync", false);
                }
            }
            catch { }

            // Remove Uninstall registry key
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false);
            }
            catch { }

            // Remove shortcuts
            try
            {
                string startMenuLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs",
                    AppName + ".lnk");
                if (File.Exists(startMenuLnk)) File.Delete(startMenuLnk);
            }
            catch { }

            try
            {
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    AppName + ".lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
            }
            catch { }

            // Remove installed exe and schedule directory cleanup if running from Uninstall.exe
            string installDir = GetInstallDir();
            string installedExe = GetInstalledExePath();
            try
            {
                if (File.Exists(installedExe)) File.Delete(installedExe);
            }
            catch { }

            try
            {
                string currentExe = Application.ExecutablePath;
                if (currentExe.StartsWith(installDir, StringComparison.OrdinalIgnoreCase))
                {
                    // Self-delete folder after process exits
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/C ping 127.0.0.1 -n 2 > nul & rmdir /S /Q \"" + installDir + "\"",
                        WindowStyle = ProcessWindowStyle.Hidden,
                        CreateNoWindow = true
                    });
                }
                else if (Directory.Exists(installDir))
                {
                    Directory.Delete(installDir, true);
                }
            }
            catch { }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });

                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch { }
        }

        public static Icon CreateSetupIcon()
        {
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                return SystemIcons.Application;
            }
        }
    }

    internal class SetupForm : Form
    {
        private readonly CheckBox _chkStartup;
        private readonly CheckBox _chkDesktop;
        private readonly CheckBox _chkLaunch;
        private readonly Button _btnInstall;
        private readonly Button _btnUninstall;
        private readonly Label _lblStatus;

        public SetupForm()
        {
            Text = InstallerCore.AppName + " Setup";
            Size = new Size(490, 340);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.White;
            Icon = InstallerCore.CreateSetupIcon();

            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(0, 120, 212)
            };

            var lblTitle = new Label
            {
                Text = InstallerCore.AppName + "  v" + InstallerCore.AppVersion,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 14)
            };

            var lblSub = new Label
            {
                Text = "Automatically syncs Windows 11 mother folder View to child folders",
                ForeColor = Color.FromArgb(230, 242, 255),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(22, 44)
            };

            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(lblSub);

            var lblPath = new Label
            {
                Text = "Install folder: " + InstallerCore.GetInstallDir(),
                AutoSize = false,
                Size = new Size(430, 24),
                Location = new Point(22, 92),
                ForeColor = Color.FromArgb(70, 70, 70)
            };

            _chkStartup = new CheckBox
            {
                Text = "Start automatically with Windows (Recommended)",
                Checked = true,
                AutoSize = true,
                Location = new Point(22, 126)
            };

            _chkDesktop = new CheckBox
            {
                Text = "Create Desktop shortcut",
                Checked = true,
                AutoSize = true,
                Location = new Point(22, 156)
            };

            _chkLaunch = new CheckBox
            {
                Text = "Launch Explorer View Sync after installation",
                Checked = true,
                AutoSize = true,
                Location = new Point(22, 186)
            };

            _lblStatus = new Label
            {
                Text = InstallerCore.IsInstalled()
                    ? "Explorer View Sync is already installed. You can reinstall or uninstall."
                    : "Click Install to set up Explorer View Sync on your PC.",
                AutoSize = false,
                Size = new Size(430, 24),
                Location = new Point(22, 222),
                ForeColor = Color.DimGray
            };

            var footerPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.FromArgb(245, 246, 248)
            };

            _btnUninstall = new Button
            {
                Text = "Uninstall",
                Width = 96,
                Height = 32,
                Location = new Point(20, 12),
                Visible = InstallerCore.IsInstalled()
            };
            _btnUninstall.Click += OnUninstallClick;

            _btnInstall = new Button
            {
                Text = InstallerCore.IsInstalled() ? "Reinstall" : "Install",
                Width = 110,
                Height = 32,
                Location = new Point(242, 12),
                BackColor = Color.FromArgb(0, 120, 212),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.Click += OnInstallClick;

            var btnClose = new Button
            {
                Text = "Close",
                Width = 90,
                Height = 32,
                Location = new Point(362, 12)
            };
            btnClose.Click += (s, e) => Close();

            footerPanel.Controls.Add(_btnUninstall);
            footerPanel.Controls.Add(_btnInstall);
            footerPanel.Controls.Add(btnClose);

            Controls.Add(lblPath);
            Controls.Add(_chkStartup);
            Controls.Add(_chkDesktop);
            Controls.Add(_chkLaunch);
            Controls.Add(_lblStatus);
            Controls.Add(headerPanel);
            Controls.Add(footerPanel);
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            try
            {
                _btnInstall.Enabled = false;
                _lblStatus.Text = "Installing...";
                Application.DoEvents();

                InstallerCore.Install(_chkStartup.Checked, _chkDesktop.Checked, _chkLaunch.Checked);

                _lblStatus.ForeColor = Color.FromArgb(16, 124, 16);
                _lblStatus.Text = "Installation completed successfully!";
                MessageBox.Show(
                    "Explorer View Sync has been installed successfully!\n\nIt is now running silently in the background. Change any mother folder's View in File Explorer and its child folders will sync automatically.",
                    InstallerCore.AppName + " Setup",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                _btnInstall.Enabled = true;
                _lblStatus.ForeColor = Color.Firebrick;
                _lblStatus.Text = "Installation failed.";
                MessageBox.Show("Installation failed:\n" + ex.Message, "Setup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnUninstallClick(object sender, EventArgs e)
        {
            if (MessageBox.Show(
                "Are you sure you want to uninstall Explorer View Sync?",
                InstallerCore.AppName + " Uninstall",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                InstallerCore.Uninstall();
                MessageBox.Show(
                    "Explorer View Sync has been uninstalled.",
                    InstallerCore.AppName + " Uninstall",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Uninstall failed:\n" + ex.Message, "Uninstall Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args != null && args.Length > 0 &&
                string.Equals(args[0], "/uninstall", StringComparison.OrdinalIgnoreCase))
            {
                if (MessageBox.Show(
                    "Are you sure you want to uninstall Explorer View Sync?",
                    InstallerCore.AppName + " Uninstall",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    InstallerCore.Uninstall();
                    MessageBox.Show(
                        "Explorer View Sync has been uninstalled.",
                        InstallerCore.AppName + " Uninstall",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return;
            }

            Application.Run(new SetupForm());
        }
    }
}
