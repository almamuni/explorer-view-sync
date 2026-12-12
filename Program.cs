using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ExplorerViewSync
{
    internal static class StartupHelper
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ExplorerViewSync";

        public static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(ValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartup(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Application.ExecutablePath;
                        key.SetValue(ValueName, "\"" + exePath + "\" --background");
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch
            {
            }
        }
    }

    internal class RulesForm : Form
    {
        private readonly SyncEngine _engine;
        private readonly Action _exitServiceCallback;
        private readonly ListView _listView;
        private readonly CheckBox _chkEnabled;
        private readonly CheckBox _chkStartup;
        private readonly Label _lblStatus;

        public RulesForm(SyncEngine engine, Action exitServiceCallback)
        {
            _engine = engine;
            _exitServiceCallback = exitServiceCallback;

            Text = "Explorer View Sync — Folder Rules";
            Size = new Size(700, 440);
            MinimumSize = new Size(560, 340);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var topPanel = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 10, 12, 6) };
            _chkEnabled = new CheckBox
            {
                Text = "Auto-Sync Mother Folder View to Child Folders",
                Checked = _engine.Enabled,
                AutoSize = true,
                Location = new Point(12, 14)
            };
            _chkEnabled.CheckedChanged += (s, e) => _engine.Enabled = _chkEnabled.Checked;

            _chkStartup = new CheckBox
            {
                Text = "Start with Windows",
                Checked = StartupHelper.IsStartupEnabled(),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(510, 14)
            };
            _chkStartup.CheckedChanged += (s, e) => StartupHelper.SetStartup(_chkStartup.Checked);

            topPanel.Controls.Add(_chkEnabled);
            topPanel.Controls.Add(_chkStartup);

            _listView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = true
            };
            _listView.Columns.Add("Mother Folder Path", 440);
            _listView.Columns.Add("Synced View", 210);

            var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(12, 8, 12, 8) };
            var btnRemove = new Button { Text = "Remove Selected", Width = 125, Height = 30, Location = new Point(12, 11) };
            btnRemove.Click += (s, e) =>
            {
                foreach (ListViewItem item in _listView.SelectedItems)
                {
                    _engine.RemoveRule(item.Text);
                }
                RefreshList();
            };

            var btnClear = new Button { Text = "Clear All Rules", Width = 115, Height = 30, Location = new Point(145, 11) };
            btnClear.Click += (s, e) =>
            {
                if (MessageBox.Show("Clear all saved folder view rules?", "Explorer View Sync",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _engine.ClearAllRules();
                    RefreshList();
                }
            };

            var btnStop = new Button
            {
                Text = "Stop Service",
                Width = 100,
                Height = 30,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(572, 11)
            };
            btnStop.Click += (s, e) =>
            {
                if (MessageBox.Show("Stop Explorer View Sync background service?", "Explorer View Sync",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    if (_exitServiceCallback != null) _exitServiceCallback();
                }
            };

            _lblStatus = new Label
            {
                Text = "Running silently in background. Closing this window keeps sync active.",
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Left,
                Location = new Point(270, 11),
                Size = new Size(292, 30),
                ForeColor = Color.DimGray
            };

            bottomPanel.Controls.Add(btnRemove);
            bottomPanel.Controls.Add(btnClear);
            bottomPanel.Controls.Add(_lblStatus);
            bottomPanel.Controls.Add(btnStop);

            Controls.Add(_listView);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);

            _engine.RulesChanged += OnRulesChanged;
            _engine.StatusLogged += OnStatusLogged;

            FormClosing += (s, e) =>
            {
                _engine.RulesChanged -= OnRulesChanged;
                _engine.StatusLogged -= OnStatusLogged;
            };

            RefreshList();
        }

        private void OnRulesChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(RefreshList));
            else RefreshList();
        }

        private void OnStatusLogged(string msg)
        {
            if (IsDisposed) return;
            Action update = () => _lblStatus.Text = msg;
            if (InvokeRequired) BeginInvoke(update);
            else update();
        }

        public void RefreshList()
        {
            _chkEnabled.Checked = _engine.Enabled;
            _chkStartup.Checked = StartupHelper.IsStartupEnabled();

            _listView.BeginUpdate();
            _listView.Items.Clear();
            foreach (var kv in _engine.GetRulesSnapshot().OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                var item = new ListViewItem(kv.Key);
                item.SubItems.Add(kv.Value.GetFriendlyName());
                _listView.Items.Add(item);
            }
            _listView.EndUpdate();
        }
    }

    internal class BackgroundSyncContext : ApplicationContext
    {
        private readonly SyncEngine _engine;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly EventWaitHandle _showUiEvent;
        private readonly Thread _signalThread;
        private readonly Control _invoker;
        private volatile bool _exiting;
        private RulesForm _rulesForm;

        public BackgroundSyncContext(bool startSilent, EventWaitHandle showUiEvent)
        {
            _engine = new SyncEngine();
            _showUiEvent = showUiEvent;

            // Hidden control for marshaling cross-thread UI activation
            _invoker = new Control();
            var unusedHandle = _invoker.Handle;

            _pollTimer = new System.Windows.Forms.Timer { Interval = 220 };
            _pollTimer.Tick += (s, e) => _engine.Poll();
            _pollTimer.Start();

            _signalThread = new Thread(ListenForShowUiSignal) { IsBackground = true };
            _signalThread.Start();

            if (!startSilent)
            {
                ShowRulesForm();
            }
        }

        private void ListenForShowUiSignal()
        {
            while (!_exiting)
            {
                try
                {
                    if (_showUiEvent.WaitOne(500))
                    {
                        if (_exiting) break;
                        if (_invoker.IsHandleCreated && !_invoker.IsDisposed)
                        {
                            _invoker.BeginInvoke(new Action(ShowRulesForm));
                        }
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        public void ShowRulesForm()
        {
            if (_rulesForm == null || _rulesForm.IsDisposed)
            {
                _rulesForm = new RulesForm(_engine, ExitApp);
            }
            _rulesForm.RefreshList();
            _rulesForm.Show();
            if (_rulesForm.WindowState == FormWindowState.Minimized)
                _rulesForm.WindowState = FormWindowState.Normal;
            _rulesForm.BringToFront();
            _rulesForm.Activate();
        }

        private void ExitApp()
        {
            _exiting = true;
            _pollTimer.Stop();
            try { _showUiEvent.Set(); } catch { }
            if (_rulesForm != null && !_rulesForm.IsDisposed)
                _rulesForm.Close();
            _invoker.Dispose();
            ExitThread();
        }
    }

    internal static class Program
    {
        private const string MutexName = "Global\\ExplorerViewSync_SingleInstance_Mutex";
        private const string ShowUiEventName = "Global\\ExplorerViewSync_ShowUI_Event";

        [STAThread]
        private static void Main(string[] args)
        {
            bool startSilent = args != null && args.Any(a =>
                string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "/background", StringComparison.OrdinalIgnoreCase));

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Already running: if user clicked shortcut (not --background), open the Rules window
                    if (!startSilent)
                    {
                        try
                        {
                            using (var evt = EventWaitHandle.OpenExisting(ShowUiEventName))
                            {
                                evt.Set();
                            }
                        }
                        catch { }
                    }
                    return;
                }

                using (var showUiEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowUiEventName))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new BackgroundSyncContext(startSilent, showUiEvent));
                }
            }
        }
    }
}
