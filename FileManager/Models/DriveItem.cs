using System.IO;

namespace FileManager.Models;

/// <summary>
/// Тип диску для локалізації
/// </summary>
public enum DriveType
{
    Unknown,
    NoRootDirectory,
    Removable,
    Fixed,
    Network,
    CDRom,
    Ram
}

public class DriveItem
{
    public string Name { get; set; } = string.Empty;
    public string RootPath { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public long TotalSize { get; set; }
    public long FreeSpace { get; set; }
    public DriveType DriveType { get; set; } = DriveType.Fixed;
    
    public long UsedSpace => TotalSize - FreeSpace;
    public double UsedPercentage => TotalSize > 0 ? (double)UsedSpace / TotalSize * 100 : 0;
    
    /// <summary>
    /// Отримує локалізований ключ для типу диску
    /// </summary>
    public string DriveTypeLocalizationKey => DriveType switch
    {
        DriveType.Fixed => "LocalDisk",
        DriveType.Removable => "RemovableDisk",
        DriveType.Network => "NetworkDrive",
        DriveType.CDRom => "CDDrive",
        DriveType.Ram => "RAMDisk",
        _ => "UnknownDrive"
    };
    
    /// <summary>
    /// Для відображення з Label якщо є, або тип диску + буква
    /// Використовується для побудови локалізованого DisplayName в UI
    /// </summary>
    public string DisplayName => string.IsNullOrEmpty(Label) 
        ? $"({Name})" 
        : $"{Label} ({Name})";
    
    /// <summary>
    /// Чи є у диска мітка (Label)
    /// </summary>
    public bool HasLabel => !string.IsNullOrEmpty(Label);
    
    public string FreeSpaceDisplay => FormatSize(FreeSpace);
    public string TotalSizeDisplay => FormatSize(TotalSize);
    
    private static string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.#} {sizes[order]}";
    }
}

