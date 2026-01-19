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
            var ext = Path.GetExtension(path).ToLowerInvariant();
            
            // Check if this is a drive root (e.g., C:\)
            bool isDrive = IsDrivePath(path);
            
            // Files with custom icons should not be cached by extension
            // .exe, .lnk, .ico, .url files have unique icons per file
            bool hasCustomIcon = ext is ".exe" or ".lnk" or ".ico" or ".url" or ".msi" or ".scr";
            
            if (hasCustomIcon && !isDirectory)
            {
                // Get unique icon for this specific file
                return GetIconFromShell(path, false, largeIcon);
            }
            
            // Drives have unique icons - get directly
            if (isDrive)
            {
                var driveKey = path.ToUpperInvariant() + (largeIcon ? "_large" : "_small");
                if (_iconCache.TryGetValue(driveKey, out var cachedDriveIcon))
                {
                    return cachedDriveIcon;
                }
                var driveIcon = GetIconFromShell(path, true, largeIcon);
                _iconCache.TryAdd(driveKey, driveIcon);
                return driveIcon;
            }
            
            // Special folders have unique icons - don't cache them generically
            if (isDirectory && IsSpecialFolder(path))
            {
                return GetIconFromShell(path, true, largeIcon);
            }
            
            // Create cache key based on extension for files, or "folder" for directories
            string cacheKey;
            if (isDirectory)
            {
                cacheKey = largeIcon ? "folder_large" : "folder_small";
            }
            else
            {
                var sizeKey = largeIcon ? "_large" : "_small";
                cacheKey = (string.IsNullOrEmpty(ext) ? "noext" : ext) + sizeKey;
            }
            
            // Check cache
            if (_iconCache.TryGetValue(cacheKey, out var cachedIcon))
            {
                return cachedIcon;
            }
            
            // For generic folder icon, use a temp path to avoid drive icon
            string iconPath = path;
            if (isDirectory)
            {
                // Use Windows folder to get standard folder icon
                iconPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\Temp";
            }
            
            // Get icon from shell
            var bitmap = GetIconFromShell(iconPath, isDirectory, largeIcon);
            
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
    /// Check if path is a drive root (e.g., C:\)
    /// </summary>
    private static bool IsDrivePath(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        
        try
        {
            var root = Path.GetPathRoot(path);
            return !string.IsNullOrEmpty(root) && 
                   path.TrimEnd('\\').Equals(root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
    
    /// <summary>
    /// Check if path is a special folder (Documents, Downloads, etc.)
    /// </summary>
    private static bool IsSpecialFolder(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        
        var specialFolders = new[]
        {
            Environment.SpecialFolder.Desktop,
            Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.MyMusic,
            Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolder.MyVideos,
            Environment.SpecialFolder.UserProfile
        };
        
        foreach (var folder in specialFolders)
        {
            try
            {
                var folderPath = Environment.GetFolderPath(folder);
                if (!string.IsNullOrEmpty(folderPath) && 
                    path.Equals(folderPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch { }
        }
        
        // Check for Downloads folder
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloadsPath = Path.Combine(userProfile, "Downloads");
        if (path.Equals(downloadsPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        
        return false;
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

