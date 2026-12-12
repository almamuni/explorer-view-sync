using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ExplorerViewSync
{
    internal class SyncEngine
    {
        private class TabState
        {
            public string Path;
            public ViewSetting View;
        }

        private readonly Dictionary<IntPtr, TabState> _tabStates = new Dictionary<IntPtr, TabState>();
        private readonly Dictionary<string, ViewSetting> _rules = new Dictionary<string, ViewSetting>(StringComparer.OrdinalIgnoreCase);
        private readonly string _rulesFilePath;

        public bool Enabled { get; set; }
        public event Action RulesChanged;
        public event Action<string> StatusLogged;

        public SyncEngine()
        {
            Enabled = true;
            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ExplorerViewSync");
            Directory.CreateDirectory(appData);
            _rulesFilePath = Path.Combine(appData, "rules.tsv");
            LoadRules();
        }

        public IReadOnlyDictionary<string, ViewSetting> GetRulesSnapshot()
        {
            return new Dictionary<string, ViewSetting>(_rules, StringComparer.OrdinalIgnoreCase);
        }

        private void RaiseRulesChanged()
        {
            Action handler = RulesChanged;
            if (handler != null) handler();
        }

        private void RaiseStatusLogged(string msg)
        {
            Action<string> handler = StatusLogged;
            if (handler != null) handler(msg);
        }

        public void RemoveRule(string folderPath)
        {
            string norm = ShellExplorerInterop.NormalizePath(folderPath);
            if (_rules.Remove(norm))
            {
                SaveRules();
                RaiseRulesChanged();
            }
        }

        public void ClearAllRules()
        {
            if (_rules.Count > 0)
            {
                _rules.Clear();
                SaveRules();
                RaiseRulesChanged();
                RaiseStatusLogged("All folder rules cleared.");
            }
        }

        public void Poll()
        {
            var tabs = ShellExplorerInterop.GetOpenExplorerTabs();
            try
            {
                var activeKeys = new HashSet<IntPtr>();

                foreach (var tab in tabs)
                {
                    activeKeys.Add(tab.TabKey);

                    TabState prev;
                    if (!_tabStates.TryGetValue(tab.TabKey, out prev))
                    {
                        // Newly discovered tab: check if it is inside a folder with an active rule
                        if (Enabled)
                        {
                            ViewSetting inherited;
                            string matchedParent;
                            if (TryFindNearestRule(tab.FolderPath, out inherited, out matchedParent))
                            {
                                if (!tab.View.Equals(inherited))
                                {
                                    if (ApplyView(tab, inherited))
                                    {
                                        tab.View = inherited;
                                        RaiseStatusLogged("Applied " + inherited.GetFriendlyName() + " to " + tab.FolderPath);
                                    }
                                }
                            }
                        }

                        _tabStates[tab.TabKey] = new TabState
                        {
                            Path = tab.FolderPath,
                            View = tab.View
                        };
                        continue;
                    }

                    bool samePath = string.Equals(prev.Path, tab.FolderPath, StringComparison.OrdinalIgnoreCase);

                    if (samePath)
                    {
                        // User stayed in the same folder — did they change the view?
                        if (!prev.View.Equals(tab.View))
                        {
                            prev.View = tab.View;

                            if (Enabled)
                            {
                                SetRuleAndClearDescendants(tab.FolderPath, tab.View);
                                RaiseStatusLogged("Saved rule: " + tab.FolderPath + " -> " + tab.View.GetFriendlyName());

                                // Also immediately sync any other open tabs that are children of this folder
                                SyncOtherOpenChildTabs(tabs, tab.TabKey, tab.FolderPath, tab.View);
                            }
                        }
                    }
                    else
                    {
                        // User navigated to a different folder in this tab!
                        if (Enabled)
                        {
                            ViewSetting inherited;
                            string matchedParent;
                            if (TryFindNearestRule(tab.FolderPath, out inherited, out matchedParent))
                            {
                                if (!tab.View.Equals(inherited))
                                {
                                    if (ApplyView(tab, inherited))
                                    {
                                        tab.View = inherited;
                                        RaiseStatusLogged("Synced " + tab.FolderPath + " -> " + inherited.GetFriendlyName() + " (from " + matchedParent + ")");
                                    }
                                }
                            }
                        }

                        prev.Path = tab.FolderPath;
                        prev.View = tab.View;
                    }
                }

                // Clean up closed tabs
                var closedKeys = _tabStates.Keys.Where(k => !activeKeys.Contains(k)).ToList();
                foreach (var key in closedKeys)
                {
                    _tabStates.Remove(key);
                }
            }
            finally
            {
                ShellExplorerInterop.ReleaseTabs(tabs);
            }
        }

        private void SyncOtherOpenChildTabs(List<ExplorerTabInfo> allTabs, IntPtr sourceTabKey, string parentPath, ViewSetting view)
        {
            foreach (var other in allTabs)
            {
                if (other.TabKey == sourceTabKey) continue;
                if (IsDescendantPath(other.FolderPath, parentPath) ||
                    string.Equals(other.FolderPath, parentPath, StringComparison.OrdinalIgnoreCase))
                {
                    if (!other.View.Equals(view))
                    {
                        if (ApplyView(other, view))
                        {
                            other.View = view;
                            TabState state;
                            if (_tabStates.TryGetValue(other.TabKey, out state))
                            {
                                state.View = view;
                            }
                        }
                    }
                }
            }
        }

        private bool ApplyView(ExplorerTabInfo tab, ViewSetting view)
        {
            try
            {
                int hr = tab.FolderView.SetViewModeAndIconSize(view.ViewMode, view.IconSize);
                return hr == 0;
            }
            catch
            {
                return false;
            }
        }

        private void SetRuleAndClearDescendants(string folderPath, ViewSetting view)
        {
            string norm = ShellExplorerInterop.NormalizePath(folderPath);
            _rules[norm] = view;

            // Remove any older rules on subfolders so the new mother folder view applies to all children
            var descendants = _rules.Keys
                .Where(k => IsDescendantPath(k, norm))
                .ToList();

            foreach (var d in descendants)
            {
                _rules.Remove(d);
            }

            SaveRules();
            RaiseRulesChanged();
        }

        private bool TryFindNearestRule(string folderPath, out ViewSetting rule, out string matchedPath)
        {
            string current = ShellExplorerInterop.NormalizePath(folderPath);
            while (!string.IsNullOrEmpty(current))
            {
                if (_rules.TryGetValue(current, out rule))
                {
                    matchedPath = current;
                    return true;
                }

                string parent = GetParentPath(current);
                if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                    break;

                current = parent;
            }

            rule = default(ViewSetting);
            matchedPath = null;
            return false;
        }

        private static string GetParentPath(string path)
        {
            try
            {
                var info = Directory.GetParent(path);
                if (info == null) return null;
                return ShellExplorerInterop.NormalizePath(info.FullName);
            }
            catch
            {
                return null;
            }
        }

        private static bool IsDescendantPath(string candidateChild, string parent)
        {
            if (string.IsNullOrEmpty(candidateChild) || string.IsNullOrEmpty(parent))
                return false;

            string normChild = ShellExplorerInterop.NormalizePath(candidateChild);
            string normParent = ShellExplorerInterop.NormalizePath(parent);

            if (string.Equals(normChild, normParent, StringComparison.OrdinalIgnoreCase))
                return false;

            string prefix = normParent.EndsWith("\\") ? normParent : normParent + "\\";
            return normChild.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private void LoadRules()
        {
            try
            {
                if (!File.Exists(_rulesFilePath)) return;
                foreach (string line in File.ReadAllLines(_rulesFilePath, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 3) continue;

                    int mode, size;
                    if (int.TryParse(parts[1], out mode) && int.TryParse(parts[2], out size))
                    {
                        string path = ShellExplorerInterop.NormalizePath(parts[0]);
                        if (!string.IsNullOrEmpty(path))
                        {
                            _rules[path] = new ViewSetting(mode, size);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private void SaveRules()
        {
            try
            {
                var lines = new List<string>();
                foreach (var kv in _rules.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                {
                    lines.Add(kv.Key + "\t" + kv.Value.ViewMode + "\t" + kv.Value.IconSize);
                }
                File.WriteAllLines(_rulesFilePath, lines, Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
