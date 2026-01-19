using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FileManager.Services;

namespace FileManager;

public partial class SettingsWindow : Window
{
    private readonly LocalizationService _localization;
    private ComboBox? _languageComboBox;

    public SettingsWindow()
    {
        InitializeComponent();
        
        _localization = LocalizationService.Instance;
        
        SetupWindow();
        SetupLanguageComboBox();
        UpdateLocalizedTexts();
        
        // Subscribe to language changes
        _localization.LanguageChanged += UpdateLocalizedTexts;
    }

    private void SetupWindow()
    {
        // Setup title bar dragging
        var titleBar = this.FindControl<Grid>("TitleBar");
        var dragArea = this.FindControl<Panel>("TitleBarDragArea");
        
        if (titleBar != null)
            titleBar.PointerPressed += TitleBar_PointerPressed;
        
        if (dragArea != null)
            dragArea.PointerPressed += TitleBar_PointerPressed;
        
        // Setup close buttons
        var closeButton = this.FindControl<Button>("CloseButton");
        var closeSettingsButton = this.FindControl<Button>("CloseSettingsButton");
        
        if (closeButton != null)
            closeButton.Click += (_, _) => Close();
        
        if (closeSettingsButton != null)
            closeSettingsButton.Click += (_, _) => Close();
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void SetupLanguageComboBox()
    {
        _languageComboBox = this.FindControl<ComboBox>("LanguageComboBox");
        
        if (_languageComboBox == null) return;

        // Populate with available languages
        _languageComboBox.ItemsSource = LocalizationService.AvailableLanguages;
        _languageComboBox.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<LanguageInfo>(
            (item, _) =>
            {
                var panel = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
                panel.Children.Add(new TextBlock 
                { 
                    Text = item.NativeName, 
                    Margin = new Thickness(0, 0, 8, 0),
                    FontWeight = Avalonia.Media.FontWeight.SemiBold
                });
                panel.Children.Add(new TextBlock 
                { 
                    Text = $"({item.EnglishName})", 
                    Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#606060"))
                });
                return panel;
            },
            supportsRecycling: true
        );

        // Set current selection
        var currentIndex = LocalizationService.AvailableLanguages.FindIndex(
            l => l.Language == _localization.CurrentLanguage);
        _languageComboBox.SelectedIndex = currentIndex >= 0 ? currentIndex : 0;

        // Handle selection changes
        _languageComboBox.SelectionChanged += OnLanguageSelectionChanged;
    }

    private void OnLanguageSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_languageComboBox?.SelectedItem is LanguageInfo selectedLanguage)
        {
            _localization.CurrentLanguage = selectedLanguage.Language;
        }
    }

    private void UpdateLocalizedTexts()
    {
        // Title
        if (this.FindControl<TextBlock>("TitleText") is { } titleText)
            titleText.Text = _localization["Settings"];
        
        // Language section
        if (this.FindControl<TextBlock>("LanguageSectionHeader") is { } langHeader)
            langHeader.Text = _localization["LanguageSettings"];
        
        if (this.FindControl<TextBlock>("SelectLanguageLabel") is { } selectLabel)
            selectLabel.Text = _localization["SelectLanguage"] + ":";
        
        if (this.FindControl<TextBlock>("LanguageNoteText") is { } noteText)
            noteText.Text = _localization["LanguageChangeNote"];
        
        // About section
        if (this.FindControl<TextBlock>("AboutSectionHeader") is { } aboutHeader)
            aboutHeader.Text = _localization["AboutApp"];
        
        if (this.FindControl<TextBlock>("VersionLabel") is { } versionLabel)
            versionLabel.Text = _localization["Version"] + ": ";
        
        if (this.FindControl<TextBlock>("DeveloperLabel") is { } developerLabel)
            developerLabel.Text = _localization["Developer"] + ": ";
        
        if (this.FindControl<TextBlock>("AppDescriptionText") is { } descText)
            descText.Text = _localization["AppDescription"];
        
        // Close button
        if (this.FindControl<TextBlock>("CloseButtonText") is { } closeText)
            closeText.Text = _localization["Close"];
    }

    protected override void OnClosed(EventArgs e)
    {
        _localization.LanguageChanged -= UpdateLocalizedTexts;
        base.OnClosed(e);
    }
}
