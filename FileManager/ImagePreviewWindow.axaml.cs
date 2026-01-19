using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FileManager.Services;

namespace FileManager;

public partial class ImagePreviewWindow : Window
{
    private List<string> _imageFiles = new();
    private int _currentIndex = 0;
    private double _zoomLevel = 1.0;
    private double _rotation = 0;
    private Bitmap? _currentBitmap;
    private readonly LocalizationService _localization = LocalizationService.Instance;
    
    private static readonly string[] SupportedExtensions = 
    { 
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".ico", ".webp", ".tiff", ".tif" 
    };
    
    public ImagePreviewWindow()
    {
        InitializeComponent();
        SetupWindowControls();
        SetupKeyboardShortcuts();
        SetupToolbarButtons();
        UpdateLocalizedTexts();
        
        _localization.LanguageChanged += UpdateLocalizedTexts;
    }
    
    public ImagePreviewWindow(string filePath) : this()
    {
        LoadImageAndSiblings(filePath);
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
        
        // Navigation buttons
        var prevButton = this.FindControl<Button>("PrevButton");
        var nextButton = this.FindControl<Button>("NextButton");
        
        if (prevButton != null)
            prevButton.Click += (_, _) => NavigatePrevious();
        
        if (nextButton != null)
            nextButton.Click += (_, _) => NavigateNext();
    }
    
    private void SetupKeyboardShortcuts()
    {
        KeyDown += OnKeyDown;
    }
    
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left:
                NavigatePrevious();
                e.Handled = true;
                break;
            case Key.Right:
                NavigateNext();
                e.Handled = true;
                break;
            case Key.Escape:
                Close();
                e.Handled = true;
                break;
            case Key.Add:
            case Key.OemPlus:
                ZoomIn();
                e.Handled = true;
                break;
            case Key.Subtract:
            case Key.OemMinus:
                ZoomOut();
                e.Handled = true;
                break;
            case Key.D1:
            case Key.NumPad1:
                SetActualSize();
                e.Handled = true;
                break;
            case Key.F:
                FitToWindow();
                e.Handled = true;
                break;
            case Key.L:
                RotateLeft();
                e.Handled = true;
                break;
            case Key.R:
                RotateRight();
                e.Handled = true;
                break;
            case Key.Enter:
                OpenInExternalApp();
                e.Handled = true;
                break;
            case Key.Home:
                NavigateToFirst();
                e.Handled = true;
                break;
            case Key.End:
                NavigateToLast();
                e.Handled = true;
                break;
        }
    }
    
    private void SetupToolbarButtons()
    {
        var zoomInButton = this.FindControl<Button>("ZoomInButton");
        var zoomOutButton = this.FindControl<Button>("ZoomOutButton");
        var fitButton = this.FindControl<Button>("FitButton");
        var actualSizeButton = this.FindControl<Button>("ActualSizeButton");
        var rotateLeftButton = this.FindControl<Button>("RotateLeftButton");
        var rotateRightButton = this.FindControl<Button>("RotateRightButton");
        var openExternalButton = this.FindControl<Button>("OpenExternalButton");
        
        if (zoomInButton != null)
            zoomInButton.Click += (_, _) => ZoomIn();
        
        if (zoomOutButton != null)
            zoomOutButton.Click += (_, _) => ZoomOut();
        
        if (fitButton != null)
            fitButton.Click += (_, _) => FitToWindow();
        
        if (actualSizeButton != null)
            actualSizeButton.Click += (_, _) => SetActualSize();
        
        if (rotateLeftButton != null)
            rotateLeftButton.Click += (_, _) => RotateLeft();
        
        if (rotateRightButton != null)
            rotateRightButton.Click += (_, _) => RotateRight();
        
        if (openExternalButton != null)
            openExternalButton.Click += (_, _) => OpenInExternalApp();
    }
    
    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }
    
    public void LoadImageAndSiblings(string filePath)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(directory)) return;
            
            // Find all image files in the same directory
            _imageFiles = Directory.GetFiles(directory)
                .Where(f => SupportedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f)
                .ToList();
            
            // Find the index of the current file
            _currentIndex = _imageFiles.FindIndex(f => f.Equals(filePath, StringComparison.OrdinalIgnoreCase));
            if (_currentIndex < 0) _currentIndex = 0;
            
            LoadCurrentImage();
            UpdateNavigationButtons();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading images: {ex.Message}");
            ShowError("Не вдалося завантажити зображення");
        }
    }
    
    private void LoadCurrentImage()
    {
        if (_imageFiles.Count == 0 || _currentIndex < 0 || _currentIndex >= _imageFiles.Count)
        {
            ShowError("Зображення не знайдено");
            return;
        }
        
        var filePath = _imageFiles[_currentIndex];
        
        try
        {
            ShowLoading(true);
            HideError();
            
            // Dispose previous bitmap
            _currentBitmap?.Dispose();
            _currentBitmap = null;
            
            // Load new bitmap
            _currentBitmap = new Bitmap(filePath);
            
            var previewImage = this.FindControl<Image>("PreviewImage");
            if (previewImage != null)
            {
                previewImage.Source = _currentBitmap;
                _rotation = 0;
                previewImage.RenderTransform = null;
            }
            
            // Reset zoom
            _zoomLevel = 1.0;
            UpdateZoomDisplay();
            
            // Update UI
            UpdateTitle(filePath);
            UpdateFileInfo(filePath);
            UpdateCounter();
            
            ShowLoading(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading image: {ex.Message}");
            ShowLoading(false);
            ShowError($"Не вдалося завантажити: {Path.GetFileName(filePath)}");
        }
    }
    
    private void UpdateTitle(string filePath)
    {
        var titleText = this.FindControl<TextBlock>("TitleText");
        if (titleText != null)
        {
            titleText.Text = $"Перегляд - {Path.GetFileName(filePath)}";
        }
        Title = $"Перегляд - {Path.GetFileName(filePath)}";
    }
    
    private void UpdateFileInfo(string filePath)
    {
        var fileNameText = this.FindControl<TextBlock>("FileNameText");
        var fileSizeText = this.FindControl<TextBlock>("FileSizeText");
        var dimensionsText = this.FindControl<TextBlock>("ImageDimensionsText");
        
        if (fileNameText != null)
            fileNameText.Text = Path.GetFileName(filePath);
        
        try
        {
            var fileInfo = new FileInfo(filePath);
            if (fileSizeText != null)
                fileSizeText.Text = FormatFileSize(fileInfo.Length);
        }
        catch { }
        
        if (dimensionsText != null && _currentBitmap != null)
        {
            dimensionsText.Text = $"{_currentBitmap.PixelSize.Width} × {_currentBitmap.PixelSize.Height}";
        }
    }
    
    private string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
    }
    
    private void UpdateCounter()
    {
        var counterText = this.FindControl<TextBlock>("ImageCounterText");
        if (counterText != null)
        {
            counterText.Text = $"{_currentIndex + 1} / {_imageFiles.Count}";
        }
    }
    
    private void UpdateNavigationButtons()
    {
        var prevButton = this.FindControl<Button>("PrevButton");
        var nextButton = this.FindControl<Button>("NextButton");
        
        if (prevButton != null)
            prevButton.IsEnabled = _currentIndex > 0;
        
        if (nextButton != null)
            nextButton.IsEnabled = _currentIndex < _imageFiles.Count - 1;
    }
    
    private void NavigatePrevious()
    {
        if (_currentIndex > 0)
        {
            _currentIndex--;
            LoadCurrentImage();
            UpdateNavigationButtons();
        }
    }
    
    private void NavigateNext()
    {
        if (_currentIndex < _imageFiles.Count - 1)
        {
            _currentIndex++;
            LoadCurrentImage();
            UpdateNavigationButtons();
        }
    }
    
    private void NavigateToFirst()
    {
        if (_imageFiles.Count > 0)
        {
            _currentIndex = 0;
            LoadCurrentImage();
            UpdateNavigationButtons();
        }
    }
    
    private void NavigateToLast()
    {
        if (_imageFiles.Count > 0)
        {
            _currentIndex = _imageFiles.Count - 1;
            LoadCurrentImage();
            UpdateNavigationButtons();
        }
    }
    
    private void ZoomIn()
    {
        _zoomLevel = Math.Min(_zoomLevel * 1.25, 5.0);
        ApplyZoom();
    }
    
    private void ZoomOut()
    {
        _zoomLevel = Math.Max(_zoomLevel / 1.25, 0.1);
        ApplyZoom();
    }
    
    private void FitToWindow()
    {
        _zoomLevel = 1.0;
        var previewImage = this.FindControl<Image>("PreviewImage");
        if (previewImage != null)
        {
            previewImage.Stretch = Stretch.Uniform;
            previewImage.Width = double.NaN;
            previewImage.Height = double.NaN;
        }
        UpdateZoomDisplay();
    }
    
    private void SetActualSize()
    {
        _zoomLevel = 1.0;
        var previewImage = this.FindControl<Image>("PreviewImage");
        if (previewImage != null && _currentBitmap != null)
        {
            previewImage.Stretch = Stretch.None;
            previewImage.Width = _currentBitmap.PixelSize.Width;
            previewImage.Height = _currentBitmap.PixelSize.Height;
        }
        UpdateZoomDisplay();
    }
    
    private void ApplyZoom()
    {
        var previewImage = this.FindControl<Image>("PreviewImage");
        if (previewImage != null && _currentBitmap != null)
        {
            previewImage.Stretch = Stretch.None;
            previewImage.Width = _currentBitmap.PixelSize.Width * _zoomLevel;
            previewImage.Height = _currentBitmap.PixelSize.Height * _zoomLevel;
        }
        UpdateZoomDisplay();
    }
    
    private void UpdateZoomDisplay()
    {
        var zoomText = this.FindControl<TextBlock>("ZoomLevelText");
        if (zoomText != null)
        {
            zoomText.Text = $"{_zoomLevel * 100:F0}%";
        }
    }
    
    private void RotateLeft()
    {
        _rotation -= 90;
        ApplyRotation();
    }
    
    private void RotateRight()
    {
        _rotation += 90;
        ApplyRotation();
    }
    
    private void ApplyRotation()
    {
        var previewImage = this.FindControl<Image>("PreviewImage");
        if (previewImage != null)
        {
            previewImage.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            previewImage.RenderTransform = new RotateTransform(_rotation);
        }
    }
    
    private void OpenInExternalApp()
    {
        if (_imageFiles.Count == 0 || _currentIndex < 0 || _currentIndex >= _imageFiles.Count)
            return;
        
        try
        {
            var filePath = _imageFiles[_currentIndex];
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error opening in external app: {ex.Message}");
        }
    }
    
    private void ShowLoading(bool show)
    {
        var loadingPanel = this.FindControl<Border>("LoadingPanel");
        if (loadingPanel != null)
            loadingPanel.IsVisible = show;
    }
    
    private void ShowError(string message)
    {
        var errorPanel = this.FindControl<Border>("ErrorPanel");
        var errorText = this.FindControl<TextBlock>("ErrorText");
        
        if (errorPanel != null)
            errorPanel.IsVisible = true;
        
        if (errorText != null)
            errorText.Text = message;
    }
    
    private void HideError()
    {
        var errorPanel = this.FindControl<Border>("ErrorPanel");
        if (errorPanel != null)
            errorPanel.IsVisible = false;
    }
    
    private void UpdateLocalizedTexts()
    {
        Title = _localization["ImagePreview"];
        
        // Toolbar button tooltips
        if (this.FindControl<Button>("ZoomInButton") is { } zoomInBtn)
            ToolTip.SetTip(zoomInBtn, _localization["ZoomIn"]);
        
        if (this.FindControl<Button>("ZoomOutButton") is { } zoomOutBtn)
            ToolTip.SetTip(zoomOutBtn, _localization["ZoomOut"]);
        
        if (this.FindControl<Button>("PrevButton") is { } prevBtn)
            ToolTip.SetTip(prevBtn, _localization["PreviousImage"]);
        
        if (this.FindControl<Button>("NextButton") is { } nextBtn)
            ToolTip.SetTip(nextBtn, _localization["NextImage"]);
    }
    
    protected override void OnClosed(EventArgs e)
    {
        _localization.LanguageChanged -= UpdateLocalizedTexts;
        _currentBitmap?.Dispose();
        _currentBitmap = null;
        base.OnClosed(e);
    }
    
    /// <summary>
    /// Check if a file is a supported image format
    /// </summary>
    public static bool IsImageFile(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return SupportedExtensions.Contains(ext);
    }
}
