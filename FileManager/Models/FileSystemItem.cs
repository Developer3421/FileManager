using System;

namespace FileManager.Models;

public class FileSystemItem
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long Size { get; set; }
    public DateTime DateModified { get; set; }
    public string Extension { get; set; } = string.Empty;
    
    public string SizeDisplay => IsDirectory ? "—" : FormatSize(Size);
    public string DateDisplay => DateModified.ToString("dd.MM.yyyy HH:mm");
    
    public string IconType => GetIconType();
    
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
        return $"{len:0.##} {sizes[order]}";
    }
    
    private string GetIconType()
    {
        if (IsDirectory) return "Folder";
        
        return Extension.ToLowerInvariant() switch
        {
            ".pdf" => "Pdf",
            ".doc" or ".docx" or ".odt" or ".rtf" => "Document",
            ".xls" or ".xlsx" or ".csv" => "Spreadsheet",
            ".ppt" or ".pptx" => "Presentation",
            ".txt" or ".md" => "Text",
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".svg" or ".webp" => "Image",
            ".mp3" or ".wav" or ".flac" or ".ogg" or ".m4a" => "Audio",
            ".mp4" or ".mkv" or ".avi" or ".mov" or ".wmv" or ".webm" => "Video",
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "Archive",
            ".exe" or ".msi" => "Executable",
            ".cs" or ".cpp" or ".c" or ".h" or ".py" or ".js" or ".ts" or ".html" or ".css" or ".json" or ".xml" or ".axaml" or ".xaml" => "Code",
            ".dll" or ".so" => "Library",
            _ => "File"
        };
    }
}

