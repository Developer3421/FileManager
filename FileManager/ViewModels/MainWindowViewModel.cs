using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using FileManager.Models;
using FileManager.Services;

namespace FileManager.ViewModels;

public enum SortBy { Name, Date, Size, Type }
public enum SortDirection { Ascending, Descending }
public enum ViewMode { List, Grid }

public class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly FileSystemService _fileSystemService;
    private readonly DatabaseService _databaseService;
    private string _currentPath = string.Empty;
    private string _searchText = string.Empty;
    private FileSystemItem? _selectedItem;
    private readonly Stack<string> _backHistory = new();
    private readonly Stack<string> _forwardHistory = new();
    private bool _isThisPcView = true;
    private SortBy _sortBy = SortBy.Date;
    private SortDirection _sortDirection = SortDirection.Descending;
    private ViewMode _viewMode = ViewMode.List;
    
    public SortBy CurrentSortBy
    {
        get => _sortBy;
        set
        {
            if (_sortBy != value)
            {
                _sortBy = value;
                OnPropertyChanged();
                LoadItems();
            }
        }
    }
    
    public SortDirection CurrentSortDirection
    {
        get => _sortDirection;
        set
        {
            if (_sortDirection != value)
            {
                _sortDirection = value;
                OnPropertyChanged();
                LoadItems();
            }
        }
    }
    
    public ViewMode CurrentViewMode
    {
        get => _viewMode;
        set
        {
            if (_viewMode != value)
            {
                _viewMode = value;
                OnPropertyChanged();
            }
        }
    }
    
    public bool IsListView => _viewMode == ViewMode.List;
    public bool IsGridView => _viewMode == ViewMode.Grid;
    
    public event PropertyChangedEventHandler? PropertyChanged;
    
    public ObservableCollection<FileSystemItem> Items { get; } = new();
    public ObservableCollection<DriveItem> Drives { get; } = new();
    public ObservableCollection<QuickAccessItem> QuickAccessItems { get; } = new();
    public ObservableCollection<BreadcrumbItem> Breadcrumbs { get; } = new();
    public ObservableCollection<FileManagerTabItem> Tabs { get; } = new();
    
    public bool IsThisPcView
    {
        get => _isThisPcView;
        set
        {
            if (_isThisPcView != value)
            {
                _isThisPcView = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsEmptyFolder));
            }
        }
    }
    
    public bool IsEmptyFolder => !IsThisPcView && Items.Count == 0;
    
    public string CurrentPath
    {
        get => _currentPath;
        set
        {
            if (_currentPath != value)
            {
                _currentPath = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusPath));
            }
        }
    }
    
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                OnPropertyChanged();
                PerformSearch();
            }
        }
    }
    
    public FileSystemItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (_selectedItem != value)
            {
                _selectedItem = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedCount));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }
    
    public bool CanGoBack => _backHistory.Count > 0;
    public bool CanGoForward => _forwardHistory.Count > 0;
    
    public int ItemCount => Items.Count;
    public int SelectedCount => SelectedItem != null ? 1 : 0;
    
    private readonly LocalizationService _localization = LocalizationService.Instance;
    
    public string StatusText
    {
        get
        {
            if (IsThisPcView)
                return $"{Drives.Count} {_localization["Drives"]}";
            return $"{ItemCount} {_localization["Items"]}" + (SelectedCount > 0 ? $" • {SelectedCount} {_localization["Selected"]}" : "");
        }
    }
    
    public string StatusPath => IsThisPcView ? _localization["ThisPC"] : CurrentPath;
    
    public string FreeSpaceText
    {
        get
        {
            if (IsThisPcView || string.IsNullOrEmpty(CurrentPath))
                return string.Empty;
            
            var drive = Drives.FirstOrDefault(d => CurrentPath.StartsWith(d.RootPath, StringComparison.OrdinalIgnoreCase));
            if (drive != null)
            {
                return $"{_localization["FreeSpace"]}: {drive.FreeSpaceDisplay} {_localization["Of"]} {drive.TotalSizeDisplay}";
            }
            return string.Empty;
        }
    }
    
    public MainWindowViewModel()
    {
        _fileSystemService = new FileSystemService();
        _databaseService = new DatabaseService();
        
        // Subscribe to language change events
        _localization.LanguageChanged += OnLanguageChanged;
        
        LoadDrives();
        LoadQuickAccess();
        
        // Load saved tabs from database
        LoadSavedTabs();
        
        // If no tabs were loaded, create a default tab
        if (Tabs.Count == 0)
        {
            Tabs.Add(new FileManagerTabItem { Title = _localization["ThisPC"], Path = string.Empty, IsActive = true });
            IsThisPcView = true;
        }
        else
        {
            // Navigate to the active tab's path
            var activeTab = Tabs.FirstOrDefault(t => t.IsActive) ?? Tabs.First();
            activeTab.IsActive = true;
            
            if (string.IsNullOrEmpty(activeTab.Path))
            {
                IsThisPcView = true;
            }
            else
            {
                IsThisPcView = false;
                CurrentPath = activeTab.Path;
                if (_fileSystemService.DirectoryExists(activeTab.Path))
                {
                    LoadItems();
                    UpdateBreadcrumbs();
                }
                else
                {
                    // Path no longer exists, go to This PC
                    activeTab.Path = string.Empty;
                    activeTab.Title = _localization["ThisPC"];
                    IsThisPcView = true;
                }
            }
        }
    }
    
    /// <summary>
    /// Завантажує збережені вкладки з БД
    /// </summary>
    private void LoadSavedTabs()
    {
        try
        {
            var savedTabs = _databaseService.LoadTabState();
            foreach (var tab in savedTabs)
            {
                Tabs.Add(tab);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading saved tabs: {ex.Message}");
        }
    }
    
    /// <summary>
    /// Зберігає поточний стан вкладок в БД
    /// </summary>
    public void SaveTabs()
    {
        try
        {
            _databaseService.SaveTabState(Tabs);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving tabs: {ex.Message}");
        }
    }
    
    public void NavigateToThisPc()
    {
        if (!IsThisPcView && !string.IsNullOrEmpty(CurrentPath))
        {
            _backHistory.Push(CurrentPath);
            _forwardHistory.Clear();
        }
        
        CurrentPath = string.Empty;
        IsThisPcView = true;
        Items.Clear();
        Breadcrumbs.Clear();
        SelectedItem = null;
        
        UpdateActiveTab();
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(ItemCount));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(FreeSpaceText));
        OnPropertyChanged(nameof(IsEmptyFolder));
    }
    
    public void LoadDrives()
    {
        Drives.Clear();
        foreach (var drive in _fileSystemService.GetDrives())
        {
            Drives.Add(drive);
        }
        OnPropertyChanged(nameof(StatusText));
    }
    
    public void LoadQuickAccess()
    {
        QuickAccessItems.Clear();
        
        var folders = _fileSystemService.GetQuickAccessFolders();
        foreach (var (name, path, iconType) in folders)
        {
            QuickAccessItems.Add(new QuickAccessItem
            {
                Name = name,
                Path = path,
                IconType = iconType
            });
        }
    }
    
    public void NavigateTo(string path, bool addToHistory = true)
    {
        System.Diagnostics.Debug.WriteLine($"NavigateTo: path={path}, addToHistory={addToHistory}");
        
        if (string.IsNullOrEmpty(path) || !_fileSystemService.DirectoryExists(path))
        {
            System.Diagnostics.Debug.WriteLine($"NavigateTo: path is empty or doesn't exist");
            return;
        }
        
        if (addToHistory)
        {
            // Always add current state to history
            if (IsThisPcView)
            {
                _backHistory.Push(string.Empty); // Push "This PC" state
            }
            else if (!string.IsNullOrEmpty(CurrentPath))
            {
                _backHistory.Push(CurrentPath);
            }
            _forwardHistory.Clear();
        }
        
        // Update state
        IsThisPcView = false;
        CurrentPath = path;
        
        // Load content
        LoadItems();
        System.Diagnostics.Debug.WriteLine($"NavigateTo: loaded {Items.Count} items");
        
        UpdateBreadcrumbs();
        UpdateActiveTab();
        
        // Notify all changes
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(FreeSpaceText));
        OnPropertyChanged(nameof(IsEmptyFolder));
        OnPropertyChanged(nameof(StatusPath));
    }
    
    public void LoadItems()
    {
        Items.Clear();
        SelectedItem = null;
        
        if (IsThisPcView) return;
        
        var items = string.IsNullOrEmpty(SearchText) 
            ? _fileSystemService.GetItems(CurrentPath)
            : _fileSystemService.SearchFiles(CurrentPath, SearchText);
        
        // Sort items - folders first, then apply sorting
        var sortedItems = SortItems(items);
        
        foreach (var item in sortedItems)
        {
            Items.Add(item);
        }
        
        OnPropertyChanged(nameof(ItemCount));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsEmptyFolder));
    }
    
    private IEnumerable<FileSystemItem> SortItems(IEnumerable<FileSystemItem> items)
    {
        // Separate folders and files
        var folders = items.Where(i => i.IsDirectory);
        var files = items.Where(i => !i.IsDirectory);
        
        // Apply sorting to each group
        folders = ApplySorting(folders);
        files = ApplySorting(files);
        
        // Always show folders first
        return folders.Concat(files);
    }
    
    private IEnumerable<FileSystemItem> ApplySorting(IEnumerable<FileSystemItem> items)
    {
        return (_sortBy, _sortDirection) switch
        {
            (SortBy.Name, SortDirection.Ascending) => items.OrderBy(i => i.Name),
            (SortBy.Name, SortDirection.Descending) => items.OrderByDescending(i => i.Name),
            (SortBy.Date, SortDirection.Ascending) => items.OrderBy(i => i.DateModified),
            (SortBy.Date, SortDirection.Descending) => items.OrderByDescending(i => i.DateModified),
            (SortBy.Size, SortDirection.Ascending) => items.OrderBy(i => i.Size),
            (SortBy.Size, SortDirection.Descending) => items.OrderByDescending(i => i.Size),
            (SortBy.Type, SortDirection.Ascending) => items.OrderBy(i => i.Extension),
            (SortBy.Type, SortDirection.Descending) => items.OrderByDescending(i => i.Extension),
            _ => items.OrderByDescending(i => i.DateModified)
        };
    }
    
    public void UpdateBreadcrumbs()
    {
        Breadcrumbs.Clear();
        
        if (IsThisPcView || string.IsNullOrEmpty(CurrentPath))
            return;
        
        var parts = _fileSystemService.GetPathParts(CurrentPath);
        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var name = i == 0 ? GetDriveName(part) : System.IO.Path.GetFileName(part);
            if (string.IsNullOrEmpty(name)) name = part;
            
            Breadcrumbs.Add(new BreadcrumbItem
            {
                Name = name,
                FullPath = part,
                IsLast = i == parts.Count - 1
            });
        }
    }
    
    private string GetDriveName(string path)
    {
        var drive = Drives.FirstOrDefault(d => d.RootPath.Equals(path, StringComparison.OrdinalIgnoreCase));
        return drive?.DisplayName ?? path.TrimEnd('\\');
    }
    
    private void UpdateActiveTab()
    {
        var activeTab = Tabs.FirstOrDefault(t => t.IsActive);
        if (activeTab != null)
        {
            activeTab.Path = CurrentPath;
            activeTab.Title = GetFolderDisplayName(CurrentPath);
            
            // Save tabs state after update
            SaveTabs();
        }
    }
    
    private string GetFolderDisplayName(string path)
    {
        if (string.IsNullOrEmpty(path)) return _localization["ThisPC"];
        
        var name = System.IO.Path.GetFileName(path);
        if (string.IsNullOrEmpty(name))
        {
            var drive = Drives.FirstOrDefault(d => d.RootPath.Equals(path, StringComparison.OrdinalIgnoreCase));
            return drive?.Name ?? path;
        }
        return name;
    }
    
    public void GoBack()
    {
        if (_backHistory.Count > 0)
        {
            if (IsThisPcView)
                _forwardHistory.Push(string.Empty);
            else
                _forwardHistory.Push(CurrentPath);
            
            var previousPath = _backHistory.Pop();
            
            if (string.IsNullOrEmpty(previousPath))
                NavigateToThisPc();
            else
                NavigateTo(previousPath, false);
        }
    }
    
    public void GoForward()
    {
        if (_forwardHistory.Count > 0)
        {
            if (IsThisPcView)
                _backHistory.Push(string.Empty);
            else
                _backHistory.Push(CurrentPath);
            
            var nextPath = _forwardHistory.Pop();
            
            if (string.IsNullOrEmpty(nextPath))
                NavigateToThisPc();
            else
                NavigateTo(nextPath, false);
        }
    }
    
    public void GoUp()
    {
        if (IsThisPcView) return;
        
        var parentPath = _fileSystemService.GetParentPath(CurrentPath);
        if (parentPath != CurrentPath)
            NavigateTo(parentPath);
        else
            NavigateToThisPc();
    }
    
    public void Refresh()
    {
        LoadDrives();
        if (!IsThisPcView)
            LoadItems();
    }
    
    public void OpenItem(FileSystemItem item)
    {
        System.Diagnostics.Debug.WriteLine($"OpenItem: {item.Name}, IsDirectory: {item.IsDirectory}, FullPath: {item.FullPath}");
        
        if (item.IsDirectory)
        {
            NavigateTo(item.FullPath);
        }
        else
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = item.FullPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error opening file: {ex.Message}");
            }
        }
    }
    
    public void NavigateToDrive(DriveItem drive)
    {
        NavigateTo(drive.RootPath);
    }
    
    public void NavigateToQuickAccess(QuickAccessItem item)
    {
        NavigateTo(item.Path);
    }
    
    public void NavigateToBreadcrumb(BreadcrumbItem item)
    {
        NavigateTo(item.FullPath);
    }
    
    private void PerformSearch()
    {
        if (!IsThisPcView)
            LoadItems();
    }
    
    public void AddNewTab()
    {
        foreach (var tab in Tabs)
        {
            tab.IsActive = false;
        }
        
        var newTab = new FileManagerTabItem
        {
            Title = _localization["ThisPC"],
            Path = string.Empty,
            IsActive = true
        };
        
        Tabs.Add(newTab);
        _backHistory.Clear();
        _forwardHistory.Clear();
        
        IsThisPcView = true;
        CurrentPath = string.Empty;
        Items.Clear();
        Breadcrumbs.Clear();
        SelectedItem = null;
        
        // Save tabs state
        SaveTabs();
        
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsEmptyFolder));
    }
    
    public void CloseTab(FileManagerTabItem tab)
    {
        if (Tabs.Count <= 1) return;
        
        var index = Tabs.IndexOf(tab);
        var wasActive = tab.IsActive;
        
        Tabs.Remove(tab);
        
        if (wasActive && Tabs.Count > 0)
        {
            var newActiveIndex = Math.Min(index, Tabs.Count - 1);
            var newActiveTab = Tabs[newActiveIndex];
            newActiveTab.IsActive = true;
            
            if (string.IsNullOrEmpty(newActiveTab.Path))
                NavigateToThisPc();
            else
                NavigateTo(newActiveTab.Path, false);
        }
        
        // Save tabs state
        SaveTabs();
    }
    
    public void SwitchToTab(FileManagerTabItem tab)
    {
        foreach (var t in Tabs)
        {
            t.IsActive = t == tab;
        }
        
        // Save tabs state
        SaveTabs();
        
        if (string.IsNullOrEmpty(tab.Path))
            NavigateToThisPc();
        else
            NavigateTo(tab.Path, false);
    }
    
    /// <summary>
    /// Handles language change event to update all localized texts
    /// </summary>
    private void OnLanguageChanged()
    {
        // Update status bar texts
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusPath));
        OnPropertyChanged(nameof(FreeSpaceText));
        
        // Update "This PC" tab titles
        foreach (var tab in Tabs.Where(t => string.IsNullOrEmpty(t.Path)))
        {
            tab.Title = _localization["ThisPC"];
        }
    }
    
    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class QuickAccessItem
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string IconType { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
}

public class BreadcrumbItem
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public bool IsLast { get; set; }
}

