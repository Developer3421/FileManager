using System;
using System.Runtime.InteropServices;

namespace FileManager.Services;

public static class WindowsContextMenuService
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ShellExecute(
        IntPtr hwnd,
        string lpOperation,
        string lpFile,
        string lpParameters,
        string lpDirectory,
        int nShowCmd);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SHObjectProperties(
        IntPtr hwnd,
        uint shopObjectType,
        string pszObjectName,
        string pszPropertyPage);

    private const uint SHOP_FILEPATH = 0x2;

    /// <summary>
    /// Shows Windows context menu for a file or folder
    /// </summary>
    public static void ShowContextMenu(string path)
    {
        try
        {
            // Use PowerShell to invoke the context menu
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -Command \"$shell = New-Object -ComObject Shell.Application; $folder = $shell.NameSpace((Split-Path '{path}')); $item = $folder.ParseName((Split-Path '{path}' -Leaf)); $item.InvokeVerb()\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            System.Diagnostics.Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing context menu: {ex.Message}");
        }
    }

    /// <summary>
    /// Shows Windows Properties dialog for a file or folder
    /// </summary>
    public static void ShowProperties(string path)
    {
        try
        {
            SHObjectProperties(IntPtr.Zero, SHOP_FILEPATH, path, string.Empty);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing properties: {ex.Message}");
        }
    }

    /// <summary>
    /// Opens file/folder in Windows Explorer
    /// </summary>
    public static void OpenInExplorer(string path)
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
            System.Diagnostics.Debug.WriteLine($"Error opening in explorer: {ex.Message}");
        }
    }

    /// <summary>
    /// Opens folder location in Windows Explorer
    /// </summary>
    public static void OpenFolderLocation(string path)
    {
        try
        {
            var directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{path}\"",
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error opening folder location: {ex.Message}");
        }
    }

    /// <summary>
    /// Copy file/folder path to clipboard
    /// </summary>
    public static async void CopyPathToClipboard(string path, Avalonia.Controls.TopLevel topLevel)
    {
        try
        {
            var clipboard = topLevel.Clipboard;
            if (clipboard != null)
            {
                await clipboard.SetTextAsync(path);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error copying to clipboard: {ex.Message}");
        }
    }

    /// <summary>
    /// Delete file/folder to recycle bin
    /// </summary>
    public static void DeleteToRecycleBin(string path)
    {
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error deleting to recycle bin: {ex.Message}");
        }
    }

    /// <summary>
    /// Delete folder to recycle bin
    /// </summary>
    public static void DeleteFolderToRecycleBin(string path)
    {
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error deleting folder to recycle bin: {ex.Message}");
        }
    }
}

