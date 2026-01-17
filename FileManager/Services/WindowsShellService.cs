using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using System.IO;

namespace FileManager.Services;

public static class WindowsShellService
{
    #region Shell32 Imports for Icons
    
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, 
        ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
    
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
    
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }
    
    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint SHGFI_TYPENAME = 0x000000400;
    
    private const uint FILE_ATTRIBUTE_NORMAL = 0x80;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
    
    #endregion
    
    #region Shell32 Imports for Context Menu
    
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHOpenFolderAndSelectItems(IntPtr pidlFolder, uint cidl, 
        [In, MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, uint dwFlags);
    
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ILCreateFromPath(string pszPath);
    
    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);
    
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO lpExecInfo);
    
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHELLEXECUTEINFO
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpVerb;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpFile;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpParameters;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpDirectory;
        public int nShow;
        public IntPtr hInstApp;
        public IntPtr lpIDList;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpClass;
        public IntPtr hkeyClass;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr hProcess;
    }
    
    private const uint SEE_MASK_INVOKEIDLIST = 0x0000000C;
    private const int SW_SHOW = 5;
    
    #endregion
    
    /// <summary>
    /// Shows the Windows context menu for the specified path
    /// </summary>
    public static void ShowContextMenu(string path, IntPtr windowHandle)
    {
        try
        {
            var info = new SHELLEXECUTEINFO
            {
                cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
                fMask = SEE_MASK_INVOKEIDLIST,
                hwnd = windowHandle,
                lpVerb = "properties",
                lpFile = path,
                lpParameters = null,
                lpDirectory = null,
                nShow = SW_SHOW
            };
            
            // This shows properties, but for context menu we need different approach
            // ShellExecuteEx(ref info);
            
            // Alternative: Use PowerShell to invoke context menu
            InvokeContextMenuViaPowerShell(path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing context menu: {ex.Message}");
        }
    }
    
    /// <summary>
    /// Shows properties dialog for file/folder
    /// </summary>
    public static void ShowProperties(string path)
    {
        try
        {
            var info = new SHELLEXECUTEINFO
            {
                cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
                fMask = SEE_MASK_INVOKEIDLIST,
                hwnd = IntPtr.Zero,
                lpVerb = "properties",
                lpFile = path,
                lpParameters = null,
                lpDirectory = null,
                nShow = SW_SHOW
            };
            
            ShellExecuteEx(ref info);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing properties: {ex.Message}");
        }
    }
    
    /// <summary>
    /// Opens file/folder location in Explorer and selects it
    /// </summary>
    public static void OpenInExplorerAndSelect(string path)
    {
        try
        {
            IntPtr pidl = ILCreateFromPath(path);
            if (pidl != IntPtr.Zero)
            {
                try
                {
                    SHOpenFolderAndSelectItems(pidl, 0, null, 0);
                }
                finally
                {
                    ILFree(pidl);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error opening in explorer: {ex.Message}");
        }
    }
    
    private static void InvokeContextMenuViaPowerShell(string path)
    {
        try
        {
            // Escape path for PowerShell
            var escapedPath = path.Replace("'", "''");
            
            var script = $@"
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public class ShellContextMenu {{
    [DllImport(""user32.dll"")]
    public static extern IntPtr GetForegroundWindow();
    
    [DllImport(""user32.dll"", SetLastError = true)]
    public static extern bool GetCursorPos(out POINT lpPoint);
    
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT {{
        public int X;
        public int Y;
    }}
}}
'@

$shell = New-Object -ComObject Shell.Application
$folder = $shell.Namespace((Split-Path -Parent '{escapedPath}'))
$item = $folder.ParseName((Split-Path -Leaf '{escapedPath}'))
if ($item) {{
    $item.InvokeVerb()
}}
";
            
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{script.Replace("\"", "\\\"")}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
            };
            
            System.Diagnostics.Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error invoking context menu: {ex.Message}");
        }
    }
    
    /// <summary>
    /// Gets the file type description from Windows
    /// </summary>
    public static string GetFileTypeDescription(string path, bool isDirectory)
    {
        try
        {
            var shfi = new SHFILEINFO();
            uint flags = SHGFI_TYPENAME;
            
            if (isDirectory)
            {
                flags |= SHGFI_USEFILEATTRIBUTES;
                SHGetFileInfo(path, FILE_ATTRIBUTE_DIRECTORY, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
            }
            else
            {
                if (File.Exists(path))
                {
                    SHGetFileInfo(path, FILE_ATTRIBUTE_NORMAL, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
                }
                else
                {
                    flags |= SHGFI_USEFILEATTRIBUTES;
                    SHGetFileInfo(path, FILE_ATTRIBUTE_NORMAL, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
                }
            }
            
            return shfi.szTypeName ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}

