using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FileManager.Models;

namespace FileManager.Services;

public class FileSystemService
{
    public List<DriveItem> GetDrives()
    {
        var drives = new List<DriveItem>();
        
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady)
                {
                    drives.Add(new DriveItem
                    {
                        Name = drive.Name.TrimEnd('\\'),
                        RootPath = drive.RootDirectory.FullName,
                        Label = drive.VolumeLabel,
                        TotalSize = drive.TotalSize,
                        FreeSpace = drive.AvailableFreeSpace,
                        DriveType = ConvertDriveType(drive.DriveType)
                    });
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting drives: {ex.Message}");
        }
        
        return drives;
    }
    
    private static Models.DriveType ConvertDriveType(System.IO.DriveType driveType)
    {
        return driveType switch
        {
            System.IO.DriveType.Fixed => Models.DriveType.Fixed,
            System.IO.DriveType.Removable => Models.DriveType.Removable,
            System.IO.DriveType.Network => Models.DriveType.Network,
            System.IO.DriveType.CDRom => Models.DriveType.CDRom,
            System.IO.DriveType.Ram => Models.DriveType.Ram,
            System.IO.DriveType.NoRootDirectory => Models.DriveType.NoRootDirectory,
            _ => Models.DriveType.Unknown
        };
    }
    
    public List<FileSystemItem> GetItems(string path)
    {
        var items = new List<FileSystemItem>();
        
        try
        {
            var dirInfo = new DirectoryInfo(path);
            
            if (!dirInfo.Exists)
                return items;
            
            // Get directories first
            foreach (var dir in dirInfo.GetDirectories())
            {
                try
                {
                    // Skip hidden and system directories
                    if ((dir.Attributes & FileAttributes.Hidden) != 0 ||
                        (dir.Attributes & FileAttributes.System) != 0)
                        continue;
                    
                    items.Add(new FileSystemItem
                    {
                        Name = dir.Name,
                        FullPath = dir.FullName,
                        IsDirectory = true,
                        DateModified = dir.LastWriteTime,
                        Extension = string.Empty
                    });
                }
                catch (UnauthorizedAccessException)
                {
                    // Skip directories we can't access
                }
            }
            
            // Then get files
            foreach (var file in dirInfo.GetFiles())
            {
                try
                {
                    // Skip hidden and system files
                    if ((file.Attributes & FileAttributes.Hidden) != 0 ||
                        (file.Attributes & FileAttributes.System) != 0)
                        continue;
                    
                    items.Add(new FileSystemItem
                    {
                        Name = file.Name,
                        FullPath = file.FullName,
                        IsDirectory = false,
                        Size = file.Length,
                        DateModified = file.LastWriteTime,
                        Extension = file.Extension
                    });
                }
                catch (UnauthorizedAccessException)
                {
                    // Skip files we can't access
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting items: {ex.Message}");
        }
        
        return items;
    }
    
    public string GetParentPath(string path)
    {
        try
        {
            var dirInfo = new DirectoryInfo(path);
            return dirInfo.Parent?.FullName ?? path;
        }
        catch
        {
            return path;
        }
    }
    
    public bool DirectoryExists(string path)
    {
        return Directory.Exists(path);
    }
    
    public List<string> GetPathParts(string path)
    {
        var parts = new List<string>();
        
        try
        {
            var current = new DirectoryInfo(path);
            while (current != null)
            {
                parts.Insert(0, current.FullName);
                current = current.Parent;
            }
        }
        catch
        {
            parts.Add(path);
        }
        
        return parts;
    }
    
    public string GetSpecialFolder(Environment.SpecialFolder folder)
    {
        return Environment.GetFolderPath(folder);
    }
    
    public List<(string Name, string Path, string IconType)> GetQuickAccessFolders()
    {
        var folders = new List<(string Name, string Path, string IconType)>();
        
        void TryAddFolder(string name, Environment.SpecialFolder folder, string iconType)
        {
            try
            {
                var path = Environment.GetFolderPath(folder);
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                {
                    folders.Add((name, path, iconType));
                }
            }
            catch { }
        }
        
        TryAddFolder("Робочий стіл", Environment.SpecialFolder.Desktop, "Desktop");
        TryAddFolder("Завантаження", Environment.SpecialFolder.UserProfile, "Downloads");
        TryAddFolder("Документи", Environment.SpecialFolder.MyDocuments, "Documents");
        TryAddFolder("Зображення", Environment.SpecialFolder.MyPictures, "Pictures");
        TryAddFolder("Музика", Environment.SpecialFolder.MyMusic, "Music");
        TryAddFolder("Відео", Environment.SpecialFolder.MyVideos, "Videos");
        
        // Try to get Downloads folder specifically
        try
        {
            var downloadsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(downloadsPath))
            {
                // Update the Downloads entry if it exists
                var index = folders.FindIndex(f => f.IconType == "Downloads");
                if (index >= 0)
                {
                    folders[index] = ("Завантаження", downloadsPath, "Downloads");
                }
            }
        }
        catch { }
        
        return folders;
    }
    
    public List<FileSystemItem> SearchFiles(string path, string searchPattern)
    {
        var results = new List<FileSystemItem>();
        
        try
        {
            var dirInfo = new DirectoryInfo(path);
            
            foreach (var dir in dirInfo.GetDirectories($"*{searchPattern}*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    if ((dir.Attributes & FileAttributes.Hidden) == 0)
                    {
                        results.Add(new FileSystemItem
                        {
                            Name = dir.Name,
                            FullPath = dir.FullName,
                            IsDirectory = true,
                            DateModified = dir.LastWriteTime
                        });
                    }
                }
                catch { }
            }
            
            foreach (var file in dirInfo.GetFiles($"*{searchPattern}*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    if ((file.Attributes & FileAttributes.Hidden) == 0)
                    {
                        results.Add(new FileSystemItem
                        {
                            Name = file.Name,
                            FullPath = file.FullName,
                            IsDirectory = false,
                            Size = file.Length,
                            DateModified = file.LastWriteTime,
                            Extension = file.Extension
                        });
                    }
                }
                catch { }
            }
        }
        catch { }
        
        return results;
    }
}

