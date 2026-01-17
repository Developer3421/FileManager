using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FileManager.Services;

/// <summary>
/// Service to show native Windows context menu for files and folders
/// </summary>
public static class NativeContextMenuService
{
    #region COM Interfaces and Structures

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214e4-0000-0000-c000-000000000046")]
    private interface IContextMenu
    {
        [PreserveSig]
        int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

        [PreserveSig]
        int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);

        [PreserveSig]
        int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, StringBuilder pszName, uint cchMax);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214f4-0000-0000-c000-000000000046")]
    private interface IContextMenu2 : IContextMenu
    {
        [PreserveSig]
        new int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

        [PreserveSig]
        new int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);

        [PreserveSig]
        new int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, StringBuilder pszName, uint cchMax);

        [PreserveSig]
        int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719")]
    private interface IContextMenu3 : IContextMenu2
    {
        [PreserveSig]
        new int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

        [PreserveSig]
        new int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);

        [PreserveSig]
        new int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, StringBuilder pszName, uint cchMax);

        [PreserveSig]
        new int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);

        [PreserveSig]
        int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr result);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214e6-0000-0000-c000-000000000046")]
    private interface IShellFolder
    {
        [PreserveSig]
        int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName,
            out uint pchEaten, out IntPtr ppidl, ref uint pdwAttributes);

        [PreserveSig]
        int EnumObjects(IntPtr hwnd, uint grfFlags, out IntPtr ppenumIDList);

        [PreserveSig]
        int BindToObject(IntPtr pidl, IntPtr pbc, [In] ref Guid riid, out IntPtr ppv);

        [PreserveSig]
        int BindToStorage(IntPtr pidl, IntPtr pbc, [In] ref Guid riid, out IntPtr ppv);

        [PreserveSig]
        int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);

        [PreserveSig]
        int CreateViewObject(IntPtr hwndOwner, [In] ref Guid riid, out IntPtr ppv);

        [PreserveSig]
        int GetAttributesOf(uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref uint rgfInOut);

        [PreserveSig]
        int GetUIObjectOf(IntPtr hwndOwner, uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl,
            [In] ref Guid riid, IntPtr rgfReserved, out IntPtr ppv);

        [PreserveSig]
        int GetDisplayNameOf(IntPtr pidl, uint uFlags, out STRRET pName);

        [PreserveSig]
        int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName,
            uint uFlags, out IntPtr ppidlOut);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CMINVOKECOMMANDINFOEX
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        [MarshalAs(UnmanagedType.LPStr)]
        public string lpParameters;
        [MarshalAs(UnmanagedType.LPStr)]
        public string lpDirectory;
        public int nShow;
        public uint dwHotKey;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.LPStr)]
        public string lpTitle;
        public IntPtr lpVerbW;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpParametersW;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpDirectoryW;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpTitleW;
        public POINT ptInvoke;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Explicit, Size = 264)]
    private struct STRRET
    {
        [FieldOffset(0)]
        public uint uType;
        [FieldOffset(4)]
        public IntPtr pOleStr;
        [FieldOffset(4)]
        public uint uOffset;
        [FieldOffset(4)]
        public IntPtr cStr;
    }

    #endregion

    #region Win32 API

    [DllImport("shell32.dll")]
    private static extern int SHGetDesktopFolder(out IShellFolder ppshf);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ILCreateFromPath(string pszPath);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern IntPtr ILFindLastID(IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern int SHBindToParent(IntPtr pidl, [In] ref Guid riid, out IntPtr ppv, out IntPtr ppidlLast);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private const uint CMF_NORMAL = 0x00000000;
    private const uint CMF_EXPLORE = 0x00000004;
    private const uint CMF_CANRENAME = 0x00000010;
    private const uint CMF_EXTENDEDVERBS = 0x00000100;

    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_LEFTALIGN = 0x0000;

    private const int SW_SHOWNORMAL = 1;

    private static readonly Guid IID_IContextMenu = new("000214e4-0000-0000-c000-000000000046");
    private static readonly Guid IID_IShellFolder = new("000214e6-0000-0000-c000-000000000046");

    #endregion

    /// <summary>
    /// Shows the Windows context menu for the specified path at the current cursor position
    /// </summary>
    public static void ShowContextMenu(string path, IntPtr hwnd = default)
    {
        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            // Get cursor position
            GetCursorPos(out POINT pt);

            // Get window handle
            if (hwnd == IntPtr.Zero)
                hwnd = GetForegroundWindow();

            ShowContextMenuAtPoint(path, pt.X, pt.Y, hwnd);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing context menu: {ex.Message}");
            // Fallback: open in explorer
            ShowInExplorer(path);
        }
    }

    /// <summary>
    /// Shows the Windows context menu at specified coordinates
    /// </summary>
    public static void ShowContextMenuAtPoint(string path, int x, int y, IntPtr hwnd)
    {
        IntPtr pidl = IntPtr.Zero;
        IntPtr pidlChild = IntPtr.Zero;
        IntPtr pMenu = IntPtr.Zero;
        IShellFolder? parentFolder = null;
        IContextMenu? contextMenu = null;

        try
        {
            // Get PIDL for path
            pidl = ILCreateFromPath(path);
            if (pidl == IntPtr.Zero)
            {
                ShowInExplorer(path);
                return;
            }

            // Get parent folder and child PIDL
            Guid iidShellFolder = IID_IShellFolder;
            int hr = SHBindToParent(pidl, ref iidShellFolder, out IntPtr ppv, out pidlChild);
            if (hr != 0 || ppv == IntPtr.Zero)
            {
                ShowInExplorer(path);
                return;
            }

            parentFolder = (IShellFolder)Marshal.GetObjectForIUnknown(ppv);
            Marshal.Release(ppv);

            // Get IContextMenu
            IntPtr[] pidlArray = { pidlChild };
            Guid iidContextMenu = IID_IContextMenu;
            hr = parentFolder.GetUIObjectOf(hwnd, 1, pidlArray, ref iidContextMenu, IntPtr.Zero, out IntPtr pContextMenu);
            if (hr != 0 || pContextMenu == IntPtr.Zero)
            {
                ShowInExplorer(path);
                return;
            }

            contextMenu = (IContextMenu)Marshal.GetObjectForIUnknown(pContextMenu);
            Marshal.Release(pContextMenu);

            // Create popup menu
            pMenu = CreatePopupMenu();
            if (pMenu == IntPtr.Zero)
            {
                ShowInExplorer(path);
                return;
            }

            // Query context menu
            uint flags = CMF_NORMAL | CMF_EXPLORE | CMF_CANRENAME;
            contextMenu.QueryContextMenu(pMenu, 0, 1, 0x7FFF, flags);

            // Show menu and get selected command
            uint cmd = (uint)TrackPopupMenuEx(pMenu, TPM_RETURNCMD | TPM_LEFTALIGN, x, y, hwnd, IntPtr.Zero);

            if (cmd > 0)
            {
                // Invoke the selected command
                var invoke = new CMINVOKECOMMANDINFOEX
                {
                    cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(),
                    fMask = 0,
                    hwnd = hwnd,
                    lpVerb = (IntPtr)(cmd - 1),
                    lpParameters = null!,
                    lpDirectory = null!,
                    nShow = SW_SHOWNORMAL,
                    lpTitle = null!,
                    lpVerbW = IntPtr.Zero,
                    lpParametersW = null!,
                    lpDirectoryW = null!,
                    lpTitleW = null!,
                    ptInvoke = new POINT { X = x, Y = y }
                };

                contextMenu.InvokeCommand(ref invoke);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in ShowContextMenuAtPoint: {ex.Message}");
            ShowInExplorer(path);
        }
        finally
        {
            // Cleanup
            if (pMenu != IntPtr.Zero)
                DestroyMenu(pMenu);

            if (contextMenu != null)
                Marshal.ReleaseComObject(contextMenu);

            if (parentFolder != null)
                Marshal.ReleaseComObject(parentFolder);

            if (pidl != IntPtr.Zero)
                ILFree(pidl);
        }
    }

    /// <summary>
    /// Fallback: shows file in Explorer
    /// </summary>
    private static void ShowInExplorer(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{path}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error opening explorer: {ex.Message}");
        }
    }

    /// <summary>
    /// Shows Windows Properties dialog for a file or folder
    /// </summary>
    public static void ShowProperties(string path)
    {
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"properties \"{path}\"",
                UseShellExecute = true,
                Verb = "properties"
            };
            
            // Alternative method using shell32
            ShellExecuteShowProperties(path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing properties: {ex.Message}");
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO lpExecInfo);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHELLEXECUTEINFO
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public string lpVerb;
        public string lpFile;
        public string lpParameters;
        public string lpDirectory;
        public int nShow;
        public IntPtr hInstApp;
        public IntPtr lpIDList;
        public string lpClass;
        public IntPtr hkeyClass;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr hProcess;
    }

    private const uint SEE_MASK_INVOKEIDLIST = 0x0000000C;

    private static void ShellExecuteShowProperties(string path)
    {
        var info = new SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
            fMask = SEE_MASK_INVOKEIDLIST,
            hwnd = IntPtr.Zero,
            lpVerb = "properties",
            lpFile = path,
            lpParameters = "",
            lpDirectory = "",
            nShow = 5,
            lpClass = "",
        };
        
        ShellExecuteEx(ref info);
    }
}

