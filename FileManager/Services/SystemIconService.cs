using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;

namespace FileManager.Services;

public static class SystemIconService
{
    private static readonly ConcurrentDictionary<string, Bitmap?> _iconCache = new();
    
    #region Shell32 Imports
    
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
    
    /// <summary>
    /// Gets system icon for a file or folder as Avalonia Bitmap
    /// </summary>
    public static Bitmap? GetIcon(string path, bool isDirectory, bool largeIcon = false)
    {
        try
        {
            // Create cache key based on extension for files, or "folder" for directories
            string cacheKey;
            if (isDirectory)
            {
                cacheKey = "folder";
            }
            else
            {
                var ext = Path.GetExtension(path).ToLowerInvariant();
                cacheKey = string.IsNullOrEmpty(ext) ? "noext" : ext;
            }
            
            // Check cache
            if (_iconCache.TryGetValue(cacheKey, out var cachedIcon))
            {
                return cachedIcon;
            }
            
            // Get icon from shell
            var bitmap = GetIconFromShell(path, isDirectory, largeIcon);
            
            // Cache it
            _iconCache.TryAdd(cacheKey, bitmap);
            
            return bitmap;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting icon: {ex.Message}");
            return null;
        }
    }
    
    /// <summary>
    /// Gets icon for a specific file (not cached by extension)
    /// </summary>
    public static Bitmap? GetIconForFile(string path, bool largeIcon = false)
    {
        try
        {
            bool isDirectory = Directory.Exists(path);
            return GetIconFromShell(path, isDirectory, largeIcon);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting file icon: {ex.Message}");
            return null;
        }
    }
    
    private static Bitmap? GetIconFromShell(string path, bool isDirectory, bool largeIcon)
    {
        var shfi = new SHFILEINFO();
        uint flags = SHGFI_ICON | (largeIcon ? SHGFI_LARGEICON : SHGFI_SMALLICON);
        
        // If file doesn't exist, use file attributes to get generic icon
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            flags |= SHGFI_USEFILEATTRIBUTES;
        }
        
        uint fileAttributes = isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
        
        IntPtr result = SHGetFileInfo(path, fileAttributes, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
        
        if (result == IntPtr.Zero || shfi.hIcon == IntPtr.Zero)
        {
            return null;
        }
        
        try
        {
            // Convert HICON to Bitmap using System.Drawing
            using var icon = System.Drawing.Icon.FromHandle(shfi.hIcon);
            using var bmp = icon.ToBitmap();
            
            // Convert System.Drawing.Bitmap to Avalonia Bitmap
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            ms.Position = 0;
            
            return new Bitmap(ms);
        }
        finally
        {
            DestroyIcon(shfi.hIcon);
        }
    }
    
    /// <summary>
    /// Clears the icon cache
    /// </summary>
    public static void ClearCache()
    {
        foreach (var kvp in _iconCache)
        {
            kvp.Value?.Dispose();
        }
        _iconCache.Clear();
    }
    
    /// <summary>
    /// Gets file type description from Windows
    /// </summary>
    public static string GetFileTypeDescription(string path, bool isDirectory)
    {
        try
        {
            var shfi = new SHFILEINFO();
            uint flags = SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES;
            uint fileAttributes = isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
            
            SHGetFileInfo(path, fileAttributes, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
            
            return shfi.szTypeName;
        }
        catch
        {
            return string.Empty;
        }
    }
}

