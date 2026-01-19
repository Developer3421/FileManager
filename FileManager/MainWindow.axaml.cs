using System;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Layout;
using FileManager.Models;
using FileManager.Services;
using FileManager.ViewModels;

namespace FileManager;

public partial class MainWindow : Window
{
    private MainWindowViewModel _viewModel = null!;
    private readonly LocalizationService _localization;
    
    // Windows Shell32 for context menu
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ShellExecute(IntPtr hwnd, string lpOperation, string lpFile, 
        string lpParameters, string lpDirectory, int nShowCmd);
    
    public MainWindow()
    {
        InitializeComponent();
        
        _viewModel = new MainWindowViewModel();
        _localization = LocalizationService.Instance;
        DataContext = _viewModel;
        
        SetupWindowControls();
        SetupNavigationButtons();
        SetupEventHandlers();
        SetupKeyboardShortcuts();
        
        // Subscribe to window closing event to save tabs
        Closing += OnWindowClosing;
        
        // Subscribe to language changes for dynamic UI updates
        _localization.LanguageChanged += UpdateLocalizedTexts;
        
        // Initial load
        RefreshUI();
        UpdateLocalizedTexts();
    }
    
    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Unsubscribe from language changes
        _localization.LanguageChanged -= UpdateLocalizedTexts;
        
        // Save tabs state when window is closing
        _viewModel.SaveTabs();
    }
    
    private void SetupKeyboardShortcuts()
    {
        KeyDown += OnKeyDown;
    }
    
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // P key - open image preview
        if (e.Key == Key.P)
        {
            OpenImagePreview();
            e.Handled = true;
        }
        // Delete key - (future: delete file)
        else if (e.Key == Key.Delete)
        {
            // TODO: Implement delete
        }
        // F5 - Refresh
        else if (e.Key == Key.F5)
        {
            _viewModel.Refresh();
            RefreshUI();
            e.Handled = true;
        }
        // Backspace - Go back
        else if (e.Key == Key.Back)
        {
            _viewModel.GoBack();
            RefreshUI();
            e.Handled = true;
        }
    }
    
    private void OpenImagePreview()
    {
        // Check if we have a selected image file
        if (_viewModel.SelectedItem != null && !_viewModel.SelectedItem.IsDirectory)
        {
            if (ImagePreviewWindow.IsImageFile(_viewModel.SelectedItem.FullPath))
            {
                var previewWindow = new ImagePreviewWindow(_viewModel.SelectedItem.FullPath);
                previewWindow.Show();
                return;
            }
        }
        
        // If no selected image, find first image in current folder
        if (!_viewModel.IsThisPcView)
        {
            var firstImage = _viewModel.Items.FirstOrDefault(i => 
                !i.IsDirectory && ImagePreviewWindow.IsImageFile(i.FullPath));
            
            if (firstImage != null)
            {
                var previewWindow = new ImagePreviewWindow(firstImage.FullPath);
                previewWindow.Show();
            }
        }
    }
    
    private void SetupWindowControls()
    {
        var titleBar = this.FindControl<Grid>("TitleBar");
        var dragArea = this.FindControl<Panel>("TitleBarDragArea");
        
        if (titleBar != null)
            titleBar.PointerPressed += TitleBar_PointerPressed;
        
        if (dragArea != null)
            dragArea.PointerPressed += TitleBar_PointerPressed;
        
        var minimizeButton = this.FindControl<Button>("MinimizeButton");
        var maximizeButton = this.FindControl<Button>("MaximizeButton");
        var closeButton = this.FindControl<Button>("CloseButton");
        
        if (minimizeButton != null)
            minimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        
        if (maximizeButton != null)
            maximizeButton.Click += (_, _) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        
        if (closeButton != null)
            closeButton.Click += (_, _) => Close();
        
        var newWindowButton = this.FindControl<Button>("NewWindowButton");
        if (newWindowButton != null)
            newWindowButton.Click += (_, _) => new MainWindow().Show();
        
        // Settings button
        var settingsButton = this.FindControl<Button>("SettingsButton");
        if (settingsButton != null)
            settingsButton.Click += OnSettingsButtonClick;
    }
    
    private void OnSettingsButtonClick(object? sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow();
        settingsWindow.ShowDialog(this);
    }
    
    private void SetupNavigationButtons()
    {
        var backButton = this.FindControl<Button>("BackButton");
        var forwardButton = this.FindControl<Button>("ForwardButton");
        var upButton = this.FindControl<Button>("UpButton");
        var refreshButton = this.FindControl<Button>("RefreshButton");
        var addTabButton = this.FindControl<Button>("AddTabButton");
        var listViewButton = this.FindControl<Button>("ListViewButton");
        var gridViewButton = this.FindControl<Button>("GridViewButton");
        
        if (backButton != null)
            backButton.Click += (_, _) => { _viewModel.GoBack(); RefreshUI(); };
        
        if (forwardButton != null)
            forwardButton.Click += (_, _) => { _viewModel.GoForward(); RefreshUI(); };
        
        if (upButton != null)
            upButton.Click += (_, _) => { _viewModel.GoUp(); RefreshUI(); };
        
        if (refreshButton != null)
            refreshButton.Click += (_, _) => { _viewModel.Refresh(); RefreshUI(); };
        
        if (addTabButton != null)
            addTabButton.Click += (_, _) => { _viewModel.AddNewTab(); RefreshUI(); };
        
        // View toggle buttons
        if (listViewButton != null)
            listViewButton.Click += (_, _) => { SetViewMode(ViewMode.List); };
        
        if (gridViewButton != null)
            gridViewButton.Click += (_, _) => { SetViewMode(ViewMode.Grid); };
    }
    
    private void SetViewMode(ViewMode mode)
    {
        _viewModel.CurrentViewMode = mode;
        UpdateViewModeButtons();
        RefreshMainContent();
    }
    
    private void UpdateViewModeButtons()
    {
        var listViewButton = this.FindControl<Button>("ListViewButton");
        var gridViewButton = this.FindControl<Button>("GridViewButton");
        
        if (listViewButton != null)
        {
            listViewButton.Classes.Clear();
            listViewButton.Classes.Add(_viewModel.IsListView ? "accent-button" : "toolbar-button");
        }
        
        if (gridViewButton != null)
        {
            gridViewButton.Classes.Clear();
            gridViewButton.Classes.Add(_viewModel.IsGridView ? "accent-button" : "toolbar-button");
        }
    }
    
    private void SetupEventHandlers()
    {
        var searchBox = this.FindControl<TextBox>("SearchBox");
        if (searchBox != null)
        {
            searchBox.TextChanged += (_, _) =>
            {
                _viewModel.SearchText = searchBox.Text ?? string.Empty;
                RefreshFilesList();
            };
        }
        
        // Setup path bar click-to-edit functionality (like Windows Explorer)
        SetupPathBarEditing();
    }
    
    private void SetupPathBarEditing()
    {
        var pathBarContainer = this.FindControl<Border>("PathBarContainer");
        var breadcrumbScrollViewer = this.FindControl<ScrollViewer>("BreadcrumbScrollViewer");
        var breadcrumbPanel = this.FindControl<StackPanel>("BreadcrumbPanel");
        var pathEditBox = this.FindControl<TextBox>("PathEditBox");
        
        if (pathBarContainer == null || breadcrumbScrollViewer == null || pathEditBox == null) return;
        
        // Double-click on path bar to enter edit mode (like Windows Explorer)
        pathBarContainer.DoubleTapped += (_, e) =>
        {
            EnterPathEditMode();
            e.Handled = true;
        };
        
        // Also allow clicking on empty space after breadcrumbs
        if (breadcrumbScrollViewer != null)
        {
            breadcrumbScrollViewer.PointerPressed += (_, e) =>
            {
                var point = e.GetCurrentPoint(breadcrumbScrollViewer);
                if (point.Properties.IsLeftButtonPressed)
                {
                    // Check if the click is past the breadcrumb content
                    if (breadcrumbPanel != null)
                    {
                        var panelBounds = breadcrumbPanel.Bounds;
                        if (point.Position.X > panelBounds.Width + 10)
                        {
                            EnterPathEditMode();
                            e.Handled = true;
                        }
                    }
                }
            };
        }
        
        // Handle Enter key to navigate to entered path
        pathEditBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                NavigateToEnteredPath();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ExitPathEditMode();
                e.Handled = true;
            }
        };
        
        // Handle losing focus - exit edit mode
        pathEditBox.LostFocus += (_, _) =>
        {
            ExitPathEditMode();
        };
    }
    
    private void EnterPathEditMode()
    {
        var breadcrumbScrollViewer = this.FindControl<ScrollViewer>("BreadcrumbScrollViewer");
        var pathEditBox = this.FindControl<TextBox>("PathEditBox");
        
        if (breadcrumbScrollViewer == null || pathEditBox == null) return;
        
        // Set current path to edit box
        pathEditBox.Text = _viewModel.IsThisPcView ? "" : _viewModel.CurrentPath;
        
        // Switch visibility
        breadcrumbScrollViewer.IsVisible = false;
        pathEditBox.IsVisible = true;
        
        // Focus and select all
        pathEditBox.Focus();
        pathEditBox.SelectAll();
    }
    
    private void ExitPathEditMode()
    {
        var breadcrumbScrollViewer = this.FindControl<ScrollViewer>("BreadcrumbScrollViewer");
        var pathEditBox = this.FindControl<TextBox>("PathEditBox");
        
        if (breadcrumbScrollViewer == null || pathEditBox == null) return;
        
        // Switch visibility back
        breadcrumbScrollViewer.IsVisible = true;
        pathEditBox.IsVisible = false;
    }
    
    private void NavigateToEnteredPath()
    {
        var pathEditBox = this.FindControl<TextBox>("PathEditBox");
        if (pathEditBox == null) return;
        
        var enteredPath = pathEditBox.Text?.Trim() ?? "";
        
        // Exit edit mode first
        ExitPathEditMode();
        
        // Handle empty path - go to This PC
        if (string.IsNullOrEmpty(enteredPath))
        {
            _viewModel.NavigateToThisPc();
            RefreshUI();
            return;
        }
        
        // Handle special paths
        if (enteredPath.Equals("This PC", StringComparison.OrdinalIgnoreCase) ||
            enteredPath.Equals("Цей ПК", StringComparison.OrdinalIgnoreCase) ||
            enteredPath.Equals("Этот компьютер", StringComparison.OrdinalIgnoreCase))
        {
            _viewModel.NavigateToThisPc();
            RefreshUI();
            return;
        }
        
        // Try to navigate to the path
        try
        {
            // Expand environment variables
            var expandedPath = Environment.ExpandEnvironmentVariables(enteredPath);
            
            // Check if path exists
            if (System.IO.Directory.Exists(expandedPath))
            {
                _viewModel.NavigateTo(expandedPath);
                RefreshUI();
            }
            else if (System.IO.File.Exists(expandedPath))
            {
                // If it's a file, navigate to its directory
                var directory = System.IO.Path.GetDirectoryName(expandedPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    _viewModel.NavigateTo(directory);
                    RefreshUI();
                }
            }
            else
            {
                // Path doesn't exist - show error or just ignore
                System.Diagnostics.Debug.WriteLine($"Path not found: {expandedPath}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error navigating to path: {ex.Message}");
        }
    }
    
    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }
    
    private void RefreshUI()
    {
        System.Diagnostics.Debug.WriteLine($"RefreshUI called. IsThisPcView={_viewModel.IsThisPcView}, CurrentPath={_viewModel.CurrentPath}, Items.Count={_viewModel.Items.Count}");
        
        RefreshTabs();
        RefreshBreadcrumbs();
        RefreshQuickAccess();
        RefreshMainContent();
        RefreshStatusBar();
        UpdateNavigationButtons();
        UpdateViewModeButtons();
    }
    
    private void RefreshTabs()
    {
        var tabsPanel = this.FindControl<StackPanel>("TabsPanel");
        if (tabsPanel == null) return;
        
        var toRemove = tabsPanel.Children
            .OfType<Border>()
            .Where(b => b.Classes.Contains("tab"))
            .ToList();
        
        foreach (var tab in toRemove)
            tabsPanel.Children.Remove(tab);
        
        int insertIndex = 0;
        foreach (var tab in _viewModel.Tabs)
        {
            var tabBorder = CreateTabElement(tab);
            tabsPanel.Children.Insert(insertIndex++, tabBorder);
        }
    }
    
    private Border CreateTabElement(FileManagerTabItem tab)
    {
        var border = new Border
        {
            Margin = new Thickness(0, 0, 4, 0)
        };
        border.Classes.Add("tab");
        if (tab.IsActive)
            border.Classes.Add("active");
        
        var grid = new Grid
        {
            ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto")
        };
        
        // Add folder/PC icon
        Control iconControl;
        if (string.IsNullOrEmpty(tab.Path))
        {
            // This PC icon
            iconControl = new PathIcon
            {
                Data = Geometry.Parse("M4,6H20V16H4M20,18A2,2 0 0,0 22,16V6C22,4.89 21.1,4 20,4H4C2.89,4 2,4.89 2,6V16A2,2 0 0,0 4,18H0V20H24V18H20Z"),
                Width = 14,
                Height = 14,
                Foreground = this.FindResource("AccentPurpleBrush") as IBrush,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        else
        {
            // Get system icon for the folder
            var folderIcon = SystemIconService.GetIcon(tab.Path, true, false);
            if (folderIcon != null)
            {
                iconControl = new Image
                {
                    Source = folderIcon,
                    Width = 14,
                    Height = 14,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                // Fallback folder icon
                iconControl = new PathIcon
                {
                    Data = Geometry.Parse("M10,4H4C2.89,4 2,4.89 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V8C22,6.89 21.1,6 20,6H12L10,4Z"),
                    Width = 14,
                    Height = 14,
                    Foreground = this.FindResource("AccentOrangeBrush") as IBrush,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
        }
        Grid.SetColumn(iconControl, 0);
        
        var titleBlock = new TextBlock
        {
            Text = tab.Title,
            MaxWidth = 140,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleBlock.Classes.Add("tab-title");
        Grid.SetColumn(titleBlock, 1);
        
        var closeButton = new Button();
        closeButton.Classes.Add("tab-close");
        closeButton.SetValue(ToolTip.TipProperty, "Закрити вкладку");
        closeButton.Content = new PathIcon
        {
            Data = Geometry.Parse("M19,6.41L17.59,5L12,10.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L12,13.41L17.59,19L19,17.59L13.41,12L19,6.41Z"),
            Width = 10,
            Height = 10,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush
        };
        closeButton.Click += (_, _) => { _viewModel.CloseTab(tab); RefreshUI(); };
        Grid.SetColumn(closeButton, 2);
        
        grid.Children.Add(iconControl);
        grid.Children.Add(titleBlock);
        grid.Children.Add(closeButton);
        
        border.Child = grid;
        
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
            {
                _viewModel.SwitchToTab(tab);
                RefreshUI();
            }
        };
        
        return border;
    }
    
    private void RefreshBreadcrumbs()
    {
        var breadcrumbPanel = this.FindControl<StackPanel>("BreadcrumbPanel");
        if (breadcrumbPanel == null) return;
        
        breadcrumbPanel.Children.Clear();
        
        // Home (This PC) button
        var homeButton = new Button();
        homeButton.Classes.Add("breadcrumb");
        var homeStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        homeStack.Children.Add(new PathIcon
        {
            Data = Geometry.Parse("M10,20V14H14V20H19V12H22L12,3L2,12H5V20H10Z"),
            Width = 14,
            Height = 14,
            Foreground = this.FindResource("AccentPurpleBrush") as IBrush
        });
        homeStack.Children.Add(new TextBlock
        {
            Text = _localization["ThisPC"],
            FontSize = 13,
            Foreground = _viewModel.IsThisPcView 
                ? this.FindResource("AccentPurpleBrush") as IBrush 
                : this.FindResource("AppTextBrush") as IBrush,
            FontWeight = _viewModel.IsThisPcView ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center
        });
        homeButton.Content = homeStack;
        homeButton.Click += (_, _) =>
        {
            _viewModel.NavigateToThisPc();
            RefreshUI();
        };
        breadcrumbPanel.Children.Add(homeButton);
        
        foreach (var crumb in _viewModel.Breadcrumbs)
        {
            breadcrumbPanel.Children.Add(new TextBlock
            {
                Text = "›",
                FontSize = 16,
                Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0)
            });
            
            var button = new Button();
            button.Classes.Add("breadcrumb");
            button.Content = new TextBlock
            {
                Text = crumb.Name,
                FontSize = 13,
                Foreground = crumb.IsLast 
                    ? this.FindResource("AccentPurpleBrush") as IBrush 
                    : this.FindResource("AppTextBrush") as IBrush,
                FontWeight = crumb.IsLast ? FontWeight.SemiBold : FontWeight.Normal
            };
            
            var crumbPath = crumb.FullPath;
            button.Click += (_, _) =>
            {
                _viewModel.NavigateTo(crumbPath);
                RefreshUI();
            };
            
            breadcrumbPanel.Children.Add(button);
        }
    }
    
    private void RefreshQuickAccess()
    {
        var quickAccessPanel = this.FindControl<StackPanel>("QuickAccessPanel");
        if (quickAccessPanel == null) return;
        
        quickAccessPanel.Children.Clear();
        
        // This PC item
        var thisPcItem = CreateThisPcSidebarItem();
        quickAccessPanel.Children.Add(thisPcItem);
        
        // Separator
        quickAccessPanel.Children.Add(new Border
        {
            Height = 1,
            Background = this.FindResource("AppBorderBrush") as IBrush,
            Margin = new Thickness(0, 8)
        });
        
        // Quick Access Header
        quickAccessPanel.Children.Add(new TextBlock
        {
            Text = _localization["QuickAccess"],
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
            Margin = new Thickness(8, 4, 0, 8)
        });
        
        foreach (var item in _viewModel.QuickAccessItems)
        {
            var border = CreateQuickAccessItem(item);
            quickAccessPanel.Children.Add(border);
        }
        
        // Separator
        quickAccessPanel.Children.Add(new Border
        {
            Height = 1,
            Background = this.FindResource("AppBorderBrush") as IBrush,
            Margin = new Thickness(0, 8)
        });
        
        // Drives header
        quickAccessPanel.Children.Add(new TextBlock
        {
            Text = _localization["Drives"],
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
            Margin = new Thickness(8, 4, 0, 8)
        });
        
        foreach (var drive in _viewModel.Drives)
        {
            var driveItem = CreateDriveItem(drive);
            quickAccessPanel.Children.Add(driveItem);
        }
    }
    
    private Border CreateThisPcSidebarItem()
    {
        var border = new Border();
        border.Classes.Add("file-item");
        
        if (_viewModel.IsThisPcView)
            border.Classes.Add("selected");
        
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        
        stack.Children.Add(new PathIcon
        {
            Data = Geometry.Parse("M4,6H20V16H4M20,18A2,2 0 0,0 22,16V6C22,4.89 21.1,4 20,4H4C2.89,4 2,4.89 2,6V16A2,2 0 0,0 4,18H0V20H24V18H20Z"),
            Width = 18,
            Height = 18,
            Foreground = this.FindResource("AccentPurpleBrush") as IBrush
        });
        
        stack.Children.Add(new TextBlock
        {
            Text = _localization["ThisPC"],
            FontSize = 13,
            Foreground = this.FindResource("AppTextBrush") as IBrush,
            FontWeight = _viewModel.IsThisPcView ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center
        });
        
        border.Child = stack;
        
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
            {
                _viewModel.NavigateToThisPc();
                RefreshUI();
            }
        };
        
        return border;
    }
    
    private Border CreateQuickAccessItem(QuickAccessItem item)
    {
        var border = new Border();
        border.Classes.Add("file-item");
        
        if (!_viewModel.IsThisPcView && _viewModel.CurrentPath.Equals(item.Path, StringComparison.OrdinalIgnoreCase))
            border.Classes.Add("selected");
        
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        
        // Use system icons for special folders (they have unique Windows icons)
        var systemIcon = SystemIconService.GetIcon(item.Path, true, false);
        if (systemIcon != null)
        {
            stack.Children.Add(new Image
            {
                Source = systemIcon,
                Width = 18,
                Height = 18,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        else
        {
            // Fallback to custom icons
            var iconData = item.IconType switch
            {
                "Desktop" => "M21,14V4H3V14H21M21,2A2,2 0 0,1 23,4V16A2,2 0 0,1 21,18H14L16,21V22H8V21L10,18H3A2,2 0 0,1 1,16V4A2,2 0 0,1 3,2H21Z",
                "Downloads" => "M5,20H19V18H5M19,9H15V3H9V9H5L12,16L19,9Z",
                "Documents" => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20Z",
                "Pictures" => "M19,19H5V5H19M19,3H5A2,2 0 0,0 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5A2,2 0 0,0 19,3M13.96,12.29L11.21,15.83L9.25,13.47L6.5,17H17.5L13.96,12.29Z",
                "Music" => "M21,3V15.5A3.5,3.5 0 0,1 17.5,19A3.5,3.5 0 0,1 14,15.5A3.5,3.5 0 0,1 17.5,12C18.04,12 18.55,12.12 19,12.34V6.47L9,8.6V17.5A3.5,3.5 0 0,1 5.5,21A3.5,3.5 0 0,1 2,17.5A3.5,3.5 0 0,1 5.5,14C6.04,14 6.55,14.12 7,14.34V6L21,3Z",
                "Videos" => "M18,4L20,8H17L15,4H13L15,8H12L10,4H8L10,8H7L5,4H4A2,2 0 0,0 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V4H18Z",
                _ => "M10,4H4C2.89,4 2,4.89 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V8C22,6.89 21.1,6 20,6H12L10,4Z"
            };
            
            var iconColor = item.IconType switch
            {
                "Desktop" => this.FindResource("AccentPurpleBrush") as IBrush,
                "Downloads" => this.FindResource("AccentOrangeBrush") as IBrush,
                "Documents" => new SolidColorBrush(Color.Parse("#2196F3")),
                "Pictures" => new SolidColorBrush(Color.Parse("#4CAF50")),
                "Music" => new SolidColorBrush(Color.Parse("#E91E63")),
                "Videos" => new SolidColorBrush(Color.Parse("#9C27B0")),
                _ => this.FindResource("AccentOrangeBrush") as IBrush
            };
            
            stack.Children.Add(new PathIcon
            {
                Data = Geometry.Parse(iconData),
                Width = 18,
                Height = 18,
                Foreground = iconColor
            });
        }
        
        // Get localized folder name
        var localizedName = item.IconType switch
        {
            "Desktop" => _localization["Desktop"],
            "Downloads" => _localization["Downloads"],
            "Documents" => _localization["Documents"],
            "Pictures" => _localization["Pictures"],
            "Music" => _localization["Music"],
            "Videos" => _localization["Videos"],
            _ => item.Name
        };
        
        stack.Children.Add(new TextBlock
        {
            Text = localizedName,
            FontSize = 13,
            Foreground = this.FindResource("AppTextBrush") as IBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        
        border.Child = stack;
        
        var itemPath = item.Path;
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
            {
                _viewModel.NavigateTo(itemPath);
                RefreshUI();
            }
        };
        
        // Right-click context menu
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsRightButtonPressed)
            {
                ShowNativeContextMenu(itemPath);
            }
        };
        
        return border;
    }
    
    private Border CreateDriveItem(DriveItem drive)
    {
        var border = new Border();
        border.Classes.Add("file-item");
        
        if (!_viewModel.IsThisPcView && _viewModel.CurrentPath.StartsWith(drive.RootPath, StringComparison.OrdinalIgnoreCase))
            border.Classes.Add("selected");
        
        var grid = new Grid
        {
            ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto")
        };
        
        // Use system icon for drive
        var driveIcon = SystemIconService.GetIcon(drive.RootPath, true, false);
        Control iconControl;
        if (driveIcon != null)
        {
            iconControl = new Image
            {
                Source = driveIcon,
                Width = 18,
                Height = 18,
                Margin = new Thickness(0, 0, 10, 0)
            };
        }
        else
        {
            iconControl = new PathIcon
            {
                Data = Geometry.Parse("M6,2H18A2,2 0 0,1 20,4V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V4A2,2 0 0,1 6,2M12,4A6,6 0 0,0 6,10C6,13.31 8.69,16 12,16A6,6 0 0,0 18,10A6,6 0 0,0 12,4M12,8A2,2 0 0,1 14,10A2,2 0 0,1 12,12A2,2 0 0,1 10,10A2,2 0 0,1 12,8M12,18A4,4 0 0,0 8,22H16A4,4 0 0,0 12,18Z"),
                Width = 18,
                Height = 18,
                Foreground = this.FindResource("AccentPurpleBrush") as IBrush,
                Margin = new Thickness(0, 0, 10, 0)
            };
        }
        Grid.SetColumn(iconControl, 0);
        
        var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        infoStack.Children.Add(new TextBlock
        {
            Text = drive.DisplayName,
            FontSize = 13,
            Foreground = this.FindResource("AppTextBrush") as IBrush
        });
        
        var progressGrid = new Grid { Height = 4, Margin = new Thickness(0, 4, 0, 0) };
        progressGrid.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.Parse("#E5E7EB")),
            CornerRadius = new CornerRadius(2)
        });
        
        var usedWidth = Math.Max(10, drive.UsedPercentage * 1.5);
        var usedColor = drive.UsedPercentage > 90 
            ? new SolidColorBrush(Color.Parse("#EF4444")) 
            : drive.UsedPercentage > 70 
                ? this.FindResource("AccentOrangeBrush") as IBrush 
                : this.FindResource("AccentPurpleBrush") as IBrush;
        
        progressGrid.Children.Add(new Border
        {
            Background = usedColor,
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = usedWidth
        });
        infoStack.Children.Add(progressGrid);
        Grid.SetColumn(infoStack, 1);
        
        var freeText = new TextBlock
        {
            Text = drive.FreeSpaceDisplay,
            FontSize = 11,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        Grid.SetColumn(freeText, 2);
        
        grid.Children.Add(iconControl);
        grid.Children.Add(infoStack);
        grid.Children.Add(freeText);
        
        border.Child = grid;
        
        var drivePath = drive.RootPath;
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
            {
                _viewModel.NavigateTo(drivePath);
                RefreshUI();
            }
            else if (e.GetCurrentPoint(border).Properties.IsRightButtonPressed)
            {
                ShowNativeContextMenu(drivePath);
            }
        };
        
        return border;
    }
    
    private void RefreshMainContent()
    {
        System.Diagnostics.Debug.WriteLine($"RefreshMainContent: IsThisPcView={_viewModel.IsThisPcView}, Items.Count={_viewModel.Items.Count}");
        
        var thisPcPanel = this.FindControl<Border>("ThisPcPanel");
        var emptyFolderPanel = this.FindControl<Border>("EmptyFolderPanel");
        var fileListPanel = this.FindControl<Border>("FileListPanel");
        
        // Hide all panels first
        if (thisPcPanel != null) thisPcPanel.IsVisible = false;
        if (emptyFolderPanel != null) emptyFolderPanel.IsVisible = false;
        if (fileListPanel != null) fileListPanel.IsVisible = false;
        
        if (_viewModel.IsThisPcView)
        {
            // Show This PC view with drives
            System.Diagnostics.Debug.WriteLine("Showing ThisPcPanel");
            if (thisPcPanel != null) thisPcPanel.IsVisible = true;
            RefreshThisPcView();
        }
        else
        {
            // We're in a folder - check if it has items
            if (_viewModel.Items.Count == 0)
            {
                // Empty folder
                System.Diagnostics.Debug.WriteLine("Showing EmptyFolderPanel");
                if (emptyFolderPanel != null) emptyFolderPanel.IsVisible = true;
            }
            else
            {
                // Has files/folders
                System.Diagnostics.Debug.WriteLine($"Showing FileListPanel with {_viewModel.Items.Count} items");
                if (fileListPanel != null) fileListPanel.IsVisible = true;
                RefreshFilesList();
            }
        }
    }
    
    private void RefreshThisPcView()
    {
        var drivesPanel = this.FindControl<WrapPanel>("DrivesPanel");
        if (drivesPanel == null) return;
        
        drivesPanel.Children.Clear();
        
        foreach (var drive in _viewModel.Drives)
        {
            var driveCard = CreateDriveCard(drive);
            drivesPanel.Children.Add(driveCard);
        }
    }
    
    private Border CreateDriveCard(DriveItem drive)
    {
        var border = new Border
        {
            Background = this.FindResource("AppSurfaceBrush") as IBrush,
            BorderBrush = this.FindResource("AppBorderBrush") as IBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 12, 12),
            Width = 280,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        
        var grid = new Grid
        {
            RowDefinitions = RowDefinitions.Parse("Auto,Auto,Auto,Auto")
        };
        
        // Drive icon and name row
        var headerStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        
        // Use system icon for drive (large)
        var driveIcon = SystemIconService.GetIcon(drive.RootPath, true, true);
        if (driveIcon != null)
        {
            headerStack.Children.Add(new Image
            {
                Source = driveIcon,
                Width = 40,
                Height = 40
            });
        }
        else
        {
            headerStack.Children.Add(new PathIcon
            {
                Data = Geometry.Parse("M6,2H18A2,2 0 0,1 20,4V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V4A2,2 0 0,1 6,2M12,4A6,6 0 0,0 6,10C6,13.31 8.69,16 12,16A6,6 0 0,0 18,10A6,6 0 0,0 12,4M12,8A2,2 0 0,1 14,10A2,2 0 0,1 12,12A2,2 0 0,1 10,10A2,2 0 0,1 12,8M12,18A4,4 0 0,0 8,22H16A4,4 0 0,0 12,18Z"),
                Width = 40,
                Height = 40,
                Foreground = this.FindResource("AccentPurpleBrush") as IBrush
            });
        }
        
        // Get localized drive display name
        var localizedDriveType = _localization[drive.DriveTypeLocalizationKey];
        var driveDisplayName = drive.HasLabel 
            ? $"{drive.Label} ({drive.Name})" 
            : $"{localizedDriveType} ({drive.Name})";
        
        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = driveDisplayName,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = this.FindResource("AppTextBrush") as IBrush
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = drive.RootPath,
            FontSize = 12,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush
        });
        headerStack.Children.Add(titleStack);
        Grid.SetRow(headerStack, 0);
        
        // Progress bar
        var progressGrid = new Grid { Height = 8, Margin = new Thickness(0, 16, 0, 8) };
        progressGrid.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.Parse("#E5E7EB")),
            CornerRadius = new CornerRadius(4)
        });
        
        var usedWidth = drive.UsedPercentage * 2.48; // Scale to 248px max
        var usedColor = drive.UsedPercentage > 90 
            ? new SolidColorBrush(Color.Parse("#EF4444")) 
            : drive.UsedPercentage > 70 
                ? this.FindResource("AccentOrangeBrush") as IBrush 
                : this.FindResource("AccentPurpleBrush") as IBrush;
        
        progressGrid.Children.Add(new Border
        {
            Background = usedColor,
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = usedWidth
        });
        Grid.SetRow(progressGrid, 1);
        
        // Space info - localized
        var spaceStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        spaceStack.Children.Add(new TextBlock
        {
            Text = $"{_localization["FreeSpace"]}: {drive.FreeSpaceDisplay}",
            FontSize = 12,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush
        });
        spaceStack.Children.Add(new TextBlock
        {
            Text = $" {_localization["Of"]} {drive.TotalSizeDisplay}",
            FontSize = 12,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush
        });
        Grid.SetRow(spaceStack, 2);
        
        // Percentage - localized
        var percentText = new TextBlock
        {
            Text = $"{drive.UsedPercentage:F0}% {_localization["Used"]}",
            FontSize = 11,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
            Margin = new Thickness(0, 4, 0, 0)
        };
        Grid.SetRow(percentText, 3);
        
        grid.Children.Add(headerStack);
        grid.Children.Add(progressGrid);
        grid.Children.Add(spaceStack);
        grid.Children.Add(percentText);
        
        border.Child = grid;
        
        var drivePath = drive.RootPath;
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
            {
                _viewModel.NavigateTo(drivePath);
                RefreshUI();
            }
            else if (e.GetCurrentPoint(border).Properties.IsRightButtonPressed)
            {
                ShowNativeContextMenu(drivePath);
            }
        };
        
        // Hover effect
        border.PointerEntered += (_, _) => border.Background = new SolidColorBrush(Color.Parse("#FFF0E6DC"));
        border.PointerExited += (_, _) => border.Background = this.FindResource("AppSurfaceBrush") as IBrush;
        
        return border;
    }
    
    private void RefreshFilesList()
    {
        var filesPanel = this.FindControl<StackPanel>("FilesPanel");
        var filesGridPanel = this.FindControl<WrapPanel>("FilesGridPanel");
        var listViewHeader = this.FindControl<Grid>("ListViewHeader");
        
        // Toggle header visibility based on view mode
        if (listViewHeader != null)
            listViewHeader.IsVisible = _viewModel.IsListView;
        
        // Handle list view
        if (filesPanel != null)
        {
            filesPanel.IsVisible = _viewModel.IsListView;
            if (_viewModel.IsListView)
            {
                filesPanel.Children.Clear();
                foreach (var item in _viewModel.Items)
                {
                    var fileItem = CreateFileItem(item);
                    filesPanel.Children.Add(fileItem);
                }
            }
        }
        
        // Handle grid view
        if (filesGridPanel != null)
        {
            filesGridPanel.IsVisible = _viewModel.IsGridView;
            if (_viewModel.IsGridView)
            {
                filesGridPanel.Children.Clear();
                foreach (var item in _viewModel.Items)
                {
                    var gridItem = CreateFileGridItem(item);
                    filesGridPanel.Children.Add(gridItem);
                }
            }
        }
    }
    
    private Border CreateFileGridItem(FileSystemItem item)
    {
        var border = new Border
        {
            Width = 100,
            Height = 100,
            Margin = new Thickness(4),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        
        if (_viewModel.SelectedItem == item)
            border.Background = this.FindResource("ActiveTabGradient") as IBrush;
        
        var stack = new StackPanel 
        { 
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        
        // Use system icon (large)
        var icon = SystemIconService.GetIcon(item.FullPath, item.IsDirectory, true);
        if (icon != null)
        {
            stack.Children.Add(new Image
            {
                Source = icon,
                Width = 40,
                Height = 40,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }
        else
        {
            // Fallback to PathIcon
            var iconData = GetFileIconData(item);
            var iconColor = GetFileIconColor(item);
            stack.Children.Add(new PathIcon
            {
                Data = Geometry.Parse(iconData),
                Width = 40,
                Height = 40,
                Foreground = iconColor,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }
        
        stack.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontSize = 11,
            Foreground = this.FindResource("AppTextBrush") as IBrush,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 84,
            MaxHeight = 32,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        });
        
        border.Child = stack;
        
        var itemPath = item.FullPath;
        var isFolder = item.IsDirectory;
        
        border.PointerPressed += (_, e) =>
        {
            var point = e.GetCurrentPoint(border);
            
            if (point.Properties.IsLeftButtonPressed)
            {
                var now = DateTime.Now;
                
                if (_lastClickedItem == item && (now - _lastClickTime).TotalMilliseconds < 300)
                {
                    _viewModel.OpenItem(item);
                    RefreshUI();
                    _lastClickedItem = null;
                    _lastClickTime = DateTime.MinValue;
                }
                else
                {
                    _viewModel.SelectedItem = item;
                    RefreshFilesList();
                    RefreshStatusBar();
                    _lastClickedItem = item;
                    _lastClickTime = now;
                }
            }
            else if (point.Properties.IsRightButtonPressed)
            {
                _viewModel.SelectedItem = item;
                RefreshFilesList();
                ShowNativeContextMenu(item.FullPath);
            }
        };
        
        border.PointerEntered += (_, _) =>
        {
            if (_viewModel.SelectedItem != item)
                border.Background = new SolidColorBrush(Color.Parse("#10000000"));
        };
        
        border.PointerExited += (_, _) =>
        {
            if (_viewModel.SelectedItem != item)
                border.Background = Brushes.Transparent;
        };
        
        return border;
    }
    
private DateTime _lastClickTime = DateTime.MinValue;
    private FileSystemItem? _lastClickedItem;
    
    private Border CreateFileItem(FileSystemItem item)
    {
        var border = new Border();
        border.Classes.Add("file-item");
        
        if (_viewModel.SelectedItem == item)
            border.Classes.Add("selected");
        
        var grid = new Grid
        {
            ColumnDefinitions = ColumnDefinitions.Parse("*,120,150")
        };
        
        var nameStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        
        // Use system icon
        var icon = SystemIconService.GetIcon(item.FullPath, item.IsDirectory, false);
        if (icon != null)
        {
            nameStack.Children.Add(new Image
            {
                Source = icon,
                Width = 20,
                Height = 20,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        else
        {
            // Fallback to PathIcon if system icon fails
            var iconData = GetFileIconData(item);
            var iconColor = GetFileIconColor(item);
            nameStack.Children.Add(new PathIcon
            {
                Data = Geometry.Parse(iconData),
                Width = 20,
                Height = 20,
                Foreground = iconColor
            });
        }
        
        nameStack.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontSize = 13,
            Foreground = this.FindResource("AppTextBrush") as IBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetColumn(nameStack, 0);
        
        var sizeText = new TextBlock
        {
            Text = item.SizeDisplay,
            FontSize = 13,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(sizeText, 1);
        
        var dateText = new TextBlock
        {
            Text = item.DateDisplay,
            FontSize = 13,
            Foreground = this.FindResource("AppTextMutedBrush") as IBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(dateText, 2);
        
        grid.Children.Add(nameStack);
        grid.Children.Add(sizeText);
        grid.Children.Add(dateText);
        
        border.Child = grid;
        
        var itemPath = item.FullPath;
        var isFolder = item.IsDirectory;
        
        border.PointerPressed += (_, e) =>
        {
            var point = e.GetCurrentPoint(border);
            
            if (point.Properties.IsLeftButtonPressed)
            {
                var now = DateTime.Now;
                
                // Check for double click (within 300ms on the same item)
                if (_lastClickedItem == item && (now - _lastClickTime).TotalMilliseconds < 300)
                {
                    // Double click detected
                    System.Diagnostics.Debug.WriteLine($"Double click on: {item.Name}, IsDirectory: {item.IsDirectory}");
                    _viewModel.OpenItem(item);
                    RefreshUI();
                    _lastClickedItem = null;
                    _lastClickTime = DateTime.MinValue;
                }
                else
                {
                    // Single click - select
                    _viewModel.SelectedItem = item;
                    RefreshFilesList();
                    RefreshStatusBar();
                    _lastClickedItem = item;
                    _lastClickTime = now;
                }
            }
            else if (point.Properties.IsRightButtonPressed)
            {
                _viewModel.SelectedItem = item;
                RefreshFilesList();
                // Show native Windows context menu
                ShowNativeContextMenu(item.FullPath);
            }
        };
        
        return border;
    }
    
    private void ShowNativeContextMenu(string path)
    {
        try
        {
            // Show native Windows context menu
            NativeContextMenuService.ShowContextMenu(path, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error showing native context menu: {ex.Message}");
        }
    }
    
    private string GetFileIconData(FileSystemItem item)
    {
        return item.IconType switch
        {
            "Folder" => "M10,4H4C2.89,4 2,4.89 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V8C22,6.89 21.1,6 20,6H12L10,4Z",
            "Pdf" => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20M10.92,12.31C10.68,11.54 10.15,9.08 11.55,9.04C12.95,9 12.03,12.16 12.03,12.16C12.42,13.65 14.05,14.72 14.05,14.72C14.55,14.57 17.4,14.24 17,15.72C16.57,17.2 13.5,15.81 13.5,15.81C11.55,15.95 10.09,16.47 10.09,16.47C8.96,18.58 7.64,19.5 7.1,18.61C6.43,17.5 9.23,16.07 9.23,16.07C10.68,13.72 10.9,12.35 10.92,12.31Z",
            "Document" => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20Z",
            "Spreadsheet" => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20M10,13H7V11H10V13M14,13H11V11H14V13M10,16H7V14H10V16M14,16H11V14H14V16M10,19H7V17H10V19M14,19H11V17H14V19Z",
            "Presentation" => "M19,16V6H22L12,0L2,6H5V16L12,22L19,16M12,5A2,2 0 0,1 14,7A2,2 0 0,1 12,9A2,2 0 0,1 10,7A2,2 0 0,1 12,5M7,8H17V14L12,18L7,14V8Z",
            "Text" => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20M9,13V11H18V13H9M9,17V15H14V17H9Z",
            "Image" => "M19,19H5V5H19M19,3H5A2,2 0 0,0 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5A2,2 0 0,0 19,3M13.96,12.29L11.21,15.83L9.25,13.47L6.5,17H17.5L13.96,12.29Z",
            "Audio" => "M21,3V15.5A3.5,3.5 0 0,1 17.5,19A3.5,3.5 0 0,1 14,15.5A3.5,3.5 0 0,1 17.5,12C18.04,12 18.55,12.12 19,12.34V6.47L9,8.6V17.5A3.5,3.5 0 0,1 5.5,21A3.5,3.5 0 0,1 2,17.5A3.5,3.5 0 0,1 5.5,14C6.04,14 6.55,14.12 7,14.34V6L21,3Z",
            "Video" => "M18,4L20,8H17L15,4H13L15,8H12L10,4H8L10,8H7L5,4H4A2,2 0 0,0 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V4H18Z",
            "Archive" => "M14,17H12V15H10V13H12V15H14M14,9H12V11H14V13H12V11H10V9H12V7H10V5H12V7H14M19,3H5A2,2 0 0,0 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5A2,2 0 0,0 19,3M19,19H5V5H19V19Z",
            "Executable" => "M12,2A10,10 0 0,1 22,12A10,10 0 0,1 12,22A10,10 0 0,1 2,12A10,10 0 0,1 12,2M12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20A8,8 0 0,0 20,12A8,8 0 0,0 12,4M10,17L15,12L10,7V17Z",
            "Code" => "M14.6,16.6L19.2,12L14.6,7.4L16,6L22,12L16,18L14.6,16.6M9.4,16.6L4.8,12L9.4,7.4L8,6L2,12L8,18L9.4,16.6Z",
            "Library" => "M12,3L2,12H5V20H19V12H22L12,3M12,8.5C14.34,8.5 16.46,9.43 18,10.94L16.8,12.12C15.58,10.91 13.88,10.17 12,10.17C10.12,10.17 8.42,10.91 7.2,12.12L6,10.94C7.54,9.43 9.66,8.5 12,8.5M12,11.83C13.4,11.83 14.67,12.39 15.6,13.3L14.4,14.47C13.79,13.87 12.94,13.5 12,13.5C11.06,13.5 10.21,13.87 9.6,14.47L8.4,13.3C9.33,12.39 10.6,11.83 12,11.83M12,15.17C12.72,15.17 13.31,15.44 13.72,15.85L12,17.5L10.28,15.85C10.69,15.44 11.28,15.17 12,15.17Z",
            _ => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20Z"
        };
    }
    
    private IBrush? GetFileIconColor(FileSystemItem item)
    {
        return item.IconType switch
        {
            "Folder" => this.FindResource("AccentOrangeBrush") as IBrush,
            "Pdf" => new SolidColorBrush(Color.Parse("#F44336")),
            "Document" => new SolidColorBrush(Color.Parse("#2196F3")),
            "Spreadsheet" => new SolidColorBrush(Color.Parse("#4CAF50")),
            "Presentation" => new SolidColorBrush(Color.Parse("#FF5722")),
            "Text" => new SolidColorBrush(Color.Parse("#607D8B")),
            "Image" => new SolidColorBrush(Color.Parse("#4CAF50")),
            "Audio" => new SolidColorBrush(Color.Parse("#E91E63")),
            "Video" => new SolidColorBrush(Color.Parse("#9C27B0")),
            "Archive" => new SolidColorBrush(Color.Parse("#795548")),
            "Executable" => new SolidColorBrush(Color.Parse("#00BCD4")),
            "Code" => this.FindResource("AccentPurpleBrush") as IBrush,
            "Library" => new SolidColorBrush(Color.Parse("#9E9E9E")),
            _ => this.FindResource("AppTextMutedBrush") as IBrush
        };
    }
    
    private void RefreshStatusBar()
    {
        var statusText = this.FindControl<TextBlock>("StatusText");
        var freeSpaceText = this.FindControl<TextBlock>("FreeSpaceText");
        var pathText = this.FindControl<TextBlock>("PathText");
        
        if (statusText != null)
            statusText.Text = _viewModel.StatusText;
        
        if (freeSpaceText != null)
            freeSpaceText.Text = _viewModel.FreeSpaceText;
        
        if (pathText != null)
            pathText.Text = _viewModel.StatusPath;
    }
    
    private void UpdateNavigationButtons()
    {
        var backButton = this.FindControl<Button>("BackButton");
        var forwardButton = this.FindControl<Button>("ForwardButton");
        
        if (backButton != null)
            backButton.IsEnabled = _viewModel.CanGoBack;
        
        if (forwardButton != null)
            forwardButton.IsEnabled = _viewModel.CanGoForward;
    }
    
    /// <summary>
    /// Оновлює всі локалізовані тексти в інтерфейсі
    /// </summary>
    private void UpdateLocalizedTexts()
    {
        // Window title
        Title = _localization["AppTitle"];
        
        // Navigation button tooltips
        if (this.FindControl<Button>("BackButton") is { } backBtn)
            ToolTip.SetTip(backBtn, _localization["Back"]);
        
        if (this.FindControl<Button>("ForwardButton") is { } forwardBtn)
            ToolTip.SetTip(forwardBtn, _localization["Forward"]);
        
        if (this.FindControl<Button>("UpButton") is { } upBtn)
            ToolTip.SetTip(upBtn, _localization["Up"]);
        
        if (this.FindControl<Button>("RefreshButton") is { } refreshBtn)
            ToolTip.SetTip(refreshBtn, _localization["Refresh"]);
        
        // Tab buttons tooltips
        if (this.FindControl<Button>("AddTabButton") is { } addTabBtn)
            ToolTip.SetTip(addTabBtn, _localization["NewTab"]);
        
        if (this.FindControl<Button>("NewWindowButton") is { } newWinBtn)
            ToolTip.SetTip(newWinBtn, _localization["NewWindow"]);
        
        // Settings button tooltip
        if (this.FindControl<Button>("SettingsButton") is { } settingsBtn)
            ToolTip.SetTip(settingsBtn, _localization["Settings"]);
        
        // View mode button tooltips
        if (this.FindControl<Button>("ListViewButton") is { } listBtn)
            ToolTip.SetTip(listBtn, _localization["ListView"]);
        
        if (this.FindControl<Button>("GridViewButton") is { } gridBtn)
            ToolTip.SetTip(gridBtn, _localization["GridView"]);
        
        // Search placeholder
        if (this.FindControl<TextBox>("SearchBox") is { } searchBox)
            searchBox.Watermark = _localization["SearchPlaceholder"];
        
        // This PC view header
        if (this.FindControl<TextBlock>("ThisPcHeader") is { } thisPcHeader)
            thisPcHeader.Text = _localization["ThisPC"];
        
        // Devices and drives header
        if (this.FindControl<TextBlock>("DevicesAndDrivesHeader") is { } devicesHeader)
            devicesHeader.Text = _localization["DevicesAndDrives"];
        
        // Column headers
        if (this.FindControl<TextBlock>("NameColumnHeader") is { } nameCol)
            nameCol.Text = _localization["Name"];
        
        if (this.FindControl<TextBlock>("SizeColumnHeader") is { } sizeCol)
            sizeCol.Text = _localization["Size"];
        
        if (this.FindControl<TextBlock>("DateColumnHeader") is { } dateCol)
            dateCol.Text = _localization["DateModified"];
        
        // Empty folder messages
        if (this.FindControl<TextBlock>("EmptyFolderText") is { } emptyText)
            emptyText.Text = _localization["EmptyFolder"];
        
        if (this.FindControl<TextBlock>("EmptyFolderHint") is { } emptyHint)
            emptyHint.Text = _localization["DragFilesHere"];
        
        // Status bar ready text
        if (this.FindControl<TextBlock>("ReadyText") is { } readyText)
            readyText.Text = _localization["Ready"];
        
        // Refresh breadcrumbs to update "This PC" text
        RefreshBreadcrumbs();
        
        // Refresh quick access to update folder names
        RefreshQuickAccess();
        
        // Refresh status bar with localized text
        RefreshStatusBar();
        
        // Refresh tabs to update "This PC" titles
        RefreshTabs();
        
        // Refresh This PC view to update drive names with localized types
        RefreshThisPcView();
    }
}

