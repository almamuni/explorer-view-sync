using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ExplorerViewSync
{
    internal enum FolderViewMode
    {
        Auto = -1,
        Icon = 1,
        SmallIcon = 2,
        List = 3,
        Details = 4,
        Thumbnail = 5,
        Tile = 6,
        ThumbStrip = 7,
        Content = 8
    }

    internal struct ViewSetting : IEquatable<ViewSetting>
    {
        public int ViewMode;
        public int IconSize;

        public ViewSetting(int viewMode, int iconSize)
        {
            ViewMode = viewMode;
            IconSize = iconSize;
        }

        public bool Equals(ViewSetting other)
        {
            if (ViewMode != other.ViewMode)
                return false;

            // IconSize is only meaningful for Icon / Thumbnail modes
            if (ViewMode == (int)FolderViewMode.Icon || ViewMode == (int)FolderViewMode.Thumbnail)
            {
                return Math.Abs(IconSize - other.IconSize) <= 2;
            }

            return true;
        }

        public override bool Equals(object obj)
        {
            if (obj is ViewSetting)
            {
                return Equals((ViewSetting)obj);
            }
            return false;
        }

        public override int GetHashCode()
        {
            if (ViewMode == (int)FolderViewMode.Icon || ViewMode == (int)FolderViewMode.Thumbnail)
                return (ViewMode * 397) ^ IconSize;
            return ViewMode;
        }

        public string GetFriendlyName()
        {
            switch ((FolderViewMode)ViewMode)
            {
                case FolderViewMode.Icon:
                case FolderViewMode.Thumbnail:
                    if (IconSize >= 200) return "Extra Large Icons (" + IconSize + "px)";
                    if (IconSize >= 80) return "Large Icons (" + IconSize + "px)";
                    if (IconSize >= 40) return "Medium Icons (" + IconSize + "px)";
                    if (IconSize <= 20) return "Small Icons (" + IconSize + "px)";
                    return "Icons (" + IconSize + "px)";
                case FolderViewMode.SmallIcon:
                    return "Small Icons";
                case FolderViewMode.List:
                    return "List";
                case FolderViewMode.Details:
                    return "Details";
                case FolderViewMode.Tile:
                    return "Tiles";
                case FolderViewMode.Content:
                    return "Content";
                default:
                    return "Mode " + ViewMode + " (" + IconSize + "px)";
            }
        }
    }

    internal class ExplorerTabInfo
    {
        public IntPtr TabKey;
        public string FolderPath;
        public ViewSetting View;
        public ShellExplorerInterop.IFolderView2 FolderView;
    }

    internal static class ShellExplorerInterop
    {
        private static readonly Guid CLSID_ShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid SID_STopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IID_IShellBrowser = new Guid("000214E2-0000-0000-C000-000000000046");

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
        internal interface IServiceProvider
        {
            [PreserveSig]
            int QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214E2-0000-0000-C000-000000000046")]
        internal interface IShellBrowser
        {
            // IOleWindow
            [PreserveSig]
            int GetWindow(out IntPtr phwnd);
            [PreserveSig]
            int ContextSensitiveHelp(bool fEnterMode);

            // IShellBrowser
            [PreserveSig]
            int InsertMenusSB(IntPtr hmenuShared, IntPtr lpMenuWidths);
            [PreserveSig]
            int SetMenuSB(IntPtr hmenuShared, IntPtr holemenuRes, IntPtr hwndActiveObject);
            [PreserveSig]
            int RemoveMenusSB(IntPtr hmenuShared);
            [PreserveSig]
            int SetStatusTextSB([MarshalAs(UnmanagedType.LPWStr)] string pszStatusText);
            [PreserveSig]
            int EnableModelessSB(bool fEnable);
            [PreserveSig]
            int TranslateAcceleratorSB(IntPtr pmsg, ushort wID);
            [PreserveSig]
            int BrowseObject(IntPtr pidl, uint wFlags);
            [PreserveSig]
            int GetViewStateStream(uint grfMode, out IntPtr ppStrm);
            [PreserveSig]
            int GetControlWindow(uint id, out IntPtr lphwnd);
            [PreserveSig]
            int SendControlMsg(uint id, uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr pret);
            [PreserveSig]
            int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object ppshv);
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT
        {
            public int X;
            public int Y;
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("1AF3A467-214F-4298-908E-06B03E0B39F9")]
        internal interface IFolderView2
        {
            // IFolderView (14 methods)
            [PreserveSig] int GetCurrentViewMode(out uint pViewMode);
            [PreserveSig] int SetCurrentViewMode(uint ViewMode);
            [PreserveSig] int GetFolder(ref Guid riid, out IntPtr ppv);
            [PreserveSig] int Item(int iItemIndex, out IntPtr ppidl);
            [PreserveSig] int ItemCount(uint uFlags, out int pcItems);
            [PreserveSig] int Items(uint uFlags, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int GetSelectionMarkedItem(out int piItem);
            [PreserveSig] int GetFocusedItem(out int piItem);
            [PreserveSig] int GetItemPosition(IntPtr pidl, out POINT ppt);
            [PreserveSig] int GetSpacing(ref POINT ppt);
            [PreserveSig] int GetDefaultSpacing(out POINT ppt);
            [PreserveSig] int GetAutoArrange();
            [PreserveSig] int SelectItem(int iItem, uint dwFlags);
            [PreserveSig] int SelectAndPositionItems(uint cidl, IntPtr apidl, IntPtr apt, uint dwFlags);

            // IFolderView2 (methods 15..34)
            [PreserveSig] int SetGroupBy(IntPtr key, bool fAscending);
            [PreserveSig] int GetGroupBy(IntPtr pkey, out bool pfAscending);
            [PreserveSig] int SetViewProperty(IntPtr pidl, IntPtr propkey, IntPtr propvar);
            [PreserveSig] int GetViewProperty(IntPtr pidl, IntPtr propkey, IntPtr ppropvar);
            [PreserveSig] int SetTileViewProperties(IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszPropList);
            [PreserveSig] int SetExtendedTileViewProperties(IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszPropList);
            [PreserveSig] int SetText(int iType, [MarshalAs(UnmanagedType.LPWStr)] string pwszText);
            [PreserveSig] int SetCurrentFolderFlags(uint dwMask, uint dwFlags);
            [PreserveSig] int GetCurrentFolderFlags(out uint pdwFlags);
            [PreserveSig] int GetSortColumnCount(out int pcColumns);
            [PreserveSig] int SetSortColumns(IntPtr rgSortColumns, int cColumns);
            [PreserveSig] int GetSortColumns(IntPtr rgSortColumns, int cColumns);
            [PreserveSig] int GetItem(int iItem, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int GetVisibleItem(int iStart, bool fPrevious, out int piItem);
            [PreserveSig] int GetSelectedItem(int iStart, out int piItem);
            [PreserveSig] int GetSelection(bool fNoneImpliesFolder, out IntPtr ppsia);
            [PreserveSig] int GetSelectionState(IntPtr pidl, out uint pdwFlags);
            [PreserveSig] int InvokeVerbOnSelection([MarshalAs(UnmanagedType.LPWStr)] string pszVerb);
            [PreserveSig] int SetViewModeAndIconSize(int uViewMode, int iImageSize);
            [PreserveSig] int GetViewModeAndIconSize(out int puViewMode, out int piImageSize);
        }

        public static List<ExplorerTabInfo> GetOpenExplorerTabs()
        {
            var results = new List<ExplorerTabInfo>();
            object shellWindowsObj = null;

            try
            {
                Type shellWindowsType = Type.GetTypeFromCLSID(CLSID_ShellWindows);
                if (shellWindowsType == null) return results;

                shellWindowsObj = Activator.CreateInstance(shellWindowsType);
                if (shellWindowsObj == null) return results;

                object countObj = shellWindowsObj.GetType().InvokeMember(
                    "Count",
                    System.Reflection.BindingFlags.GetProperty,
                    null,
                    shellWindowsObj,
                    null);
                int count = Convert.ToInt32(countObj);

                for (int i = 0; i < count; i++)
                {
                    object windowObj = null;
                    try
                    {
                        windowObj = shellWindowsObj.GetType().InvokeMember(
                            "Item",
                            System.Reflection.BindingFlags.InvokeMethod,
                            null,
                            shellWindowsObj,
                            new object[] { i });
                        if (windowObj == null) continue;

                        string locationUrl = GetLocationUrl(windowObj);
                        string folderPath = ConvertUrlToLocalPath(locationUrl);
                        if (string.IsNullOrEmpty(folderPath)) continue;

                        var sp = windowObj as IServiceProvider;
                        if (sp == null) continue;

                        Guid sid = SID_STopLevelBrowser;
                        Guid iid = IID_IShellBrowser;
                        object browserObj;
                        int hr = sp.QueryService(ref sid, ref iid, out browserObj);
                        if (hr != 0 || browserObj == null) continue;

                        try
                        {
                            var browser = browserObj as IShellBrowser;
                            if (browser == null) continue;

                            IntPtr tabHwnd;
                            if (browser.GetWindow(out tabHwnd) != 0 || tabHwnd == IntPtr.Zero)
                                continue;

                            object shellViewObj;
                            if (browser.QueryActiveShellView(out shellViewObj) != 0 || shellViewObj == null)
                                continue;

                            var folderView2 = shellViewObj as IFolderView2;
                            if (folderView2 == null)
                            {
                                Marshal.ReleaseComObject(shellViewObj);
                                continue;
                            }

                            int viewMode, iconSize;
                            if (folderView2.GetViewModeAndIconSize(out viewMode, out iconSize) == 0)
                            {
                                results.Add(new ExplorerTabInfo
                                {
                                    TabKey = tabHwnd,
                                    FolderPath = NormalizePath(folderPath),
                                    View = new ViewSetting(viewMode, iconSize),
                                    FolderView = folderView2
                                });
                            }
                            else
                            {
                                Marshal.ReleaseComObject(folderView2);
                            }
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(browserObj);
                        }
                    }
                    catch
                    {
                        // Explorer tab may have closed mid-enumeration; ignore safely.
                    }
                    finally
                    {
                        if (windowObj != null)
                        {
                            try { Marshal.ReleaseComObject(windowObj); } catch { }
                        }
                    }
                }
            }
            catch
            {
                // Shell may be restarting; ignore safely.
            }
            finally
            {
                if (shellWindowsObj != null)
                {
                    try { Marshal.ReleaseComObject(shellWindowsObj); } catch { }
                }
            }

            return results;
        }

        public static void ReleaseTabs(List<ExplorerTabInfo> tabs)
        {
            if (tabs == null) return;
            foreach (var tab in tabs)
            {
                if (tab.FolderView != null)
                {
                    try { Marshal.ReleaseComObject(tab.FolderView); } catch { }
                    tab.FolderView = null;
                }
            }
        }

        private static string GetLocationUrl(object webBrowser)
        {
            try
            {
                object val = webBrowser.GetType().InvokeMember(
                    "LocationURL",
                    System.Reflection.BindingFlags.GetProperty,
                    null,
                    webBrowser,
                    null);
                return val as string;
            }
            catch
            {
                return null;
            }
        }

        private static string ConvertUrlToLocalPath(string locationUrl)
        {
            if (string.IsNullOrWhiteSpace(locationUrl))
                return null;

            try
            {
                Uri uri;
                if (Uri.TryCreate(locationUrl, UriKind.Absolute, out uri) && uri.IsFile)
                {
                    return uri.LocalPath;
                }
            }
            catch
            {
            }

            return null;
        }

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string trimmed = path.Trim();
            // Keep root backslash like "C:\"
            if (trimmed.Length == 3 && trimmed[1] == ':' && trimmed[2] == '\\')
                return trimmed;
            return trimmed.TrimEnd('\\', '/');
        }
    }
}
