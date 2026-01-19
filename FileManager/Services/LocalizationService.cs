using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FileManager.Services;

/// <summary>
/// Доступні мови для локалізації
/// </summary>
public enum Language
{
    Ukrainian,
    Russian,
    English,
    Turkish,
    German
}

/// <summary>
/// Інформація про мову
/// </summary>
public class LanguageInfo
{
    public Language Language { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NativeName { get; set; } = string.Empty;
    public string EnglishName { get; set; } = string.Empty;
}

/// <summary>
/// Сервіс локалізації з підтримкою 5 мов
/// </summary>
public class LocalizationService : INotifyPropertyChanged
{
    private static LocalizationService? _instance;
    public static LocalizationService Instance => _instance ??= new LocalizationService();

    private Language _currentLanguage = Language.Ukrainian;
    private readonly LanguageSettingsService _languageSettingsService;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    /// <summary>
    /// Список доступних мов
    /// </summary>
    public static List<LanguageInfo> AvailableLanguages { get; } = new()
    {
        new LanguageInfo { Language = Language.Ukrainian, Code = "uk", NativeName = "Українська", EnglishName = "Ukrainian" },
        new LanguageInfo { Language = Language.Russian, Code = "ru", NativeName = "Русский", EnglishName = "Russian" },
        new LanguageInfo { Language = Language.English, Code = "en", NativeName = "English", EnglishName = "English" },
        new LanguageInfo { Language = Language.Turkish, Code = "tr", NativeName = "Türkçe", EnglishName = "Turkish" },
        new LanguageInfo { Language = Language.German, Code = "de", NativeName = "Deutsch", EnglishName = "German" }
    };

    public Language CurrentLanguage
    {
        get => _currentLanguage;
        set
        {
            if (_currentLanguage != value)
            {
                _currentLanguage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentLanguageInfo));
                LanguageChanged?.Invoke();
                
                // Зберігаємо вибір мови в окрему БД
                _languageSettingsService.SaveLanguage(value);
            }
        }
    }

    public LanguageInfo CurrentLanguageInfo => AvailableLanguages.Find(l => l.Language == CurrentLanguage) 
        ?? AvailableLanguages[0];

    private LocalizationService()
    {
        _languageSettingsService = LanguageSettingsService.Instance;
        LoadSavedLanguage();
    }

    private void LoadSavedLanguage()
    {
        try
        {
            var savedLanguage = _languageSettingsService.LoadLanguage();
            if (savedLanguage.HasValue)
            {
                _currentLanguage = savedLanguage.Value;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading saved language: {ex.Message}");
        }
    }

    /// <summary>
    /// Отримує локалізований рядок за ключем
    /// </summary>
    public string Get(string key)
    {
        if (Translations.TryGetValue(key, out var translations))
        {
            if (translations.TryGetValue(_currentLanguage, out var value))
            {
                return value;
            }
        }
        return key; // Повертаємо ключ якщо переклад не знайдено
    }

    /// <summary>
    /// Отримує локалізований рядок за ключем (скорочений синтаксис)
    /// </summary>
    public string this[string key] => Get(key);

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #region Translations Dictionary

    private static readonly Dictionary<string, Dictionary<Language, string>> Translations = new()
    {
        // === Window titles ===
        ["AppTitle"] = new()
        {
            { Language.Ukrainian, "Файловий менеджер" },
            { Language.Russian, "Файловый менеджер" },
            { Language.English, "File Manager" },
            { Language.Turkish, "Dosya Yöneticisi" },
            { Language.German, "Dateimanager" }
        },
        ["Settings"] = new()
        {
            { Language.Ukrainian, "Налаштування" },
            { Language.Russian, "Настройки" },
            { Language.English, "Settings" },
            { Language.Turkish, "Ayarlar" },
            { Language.German, "Einstellungen" }
        },

        // === Navigation ===
        ["Back"] = new()
        {
            { Language.Ukrainian, "Назад" },
            { Language.Russian, "Назад" },
            { Language.English, "Back" },
            { Language.Turkish, "Geri" },
            { Language.German, "Zurück" }
        },
        ["Forward"] = new()
        {
            { Language.Ukrainian, "Вперед" },
            { Language.Russian, "Вперёд" },
            { Language.English, "Forward" },
            { Language.Turkish, "İleri" },
            { Language.German, "Vorwärts" }
        },
        ["Up"] = new()
        {
            { Language.Ukrainian, "Вгору" },
            { Language.Russian, "Вверх" },
            { Language.English, "Up" },
            { Language.Turkish, "Yukarı" },
            { Language.German, "Nach oben" }
        },
        ["Refresh"] = new()
        {
            { Language.Ukrainian, "Оновити" },
            { Language.Russian, "Обновить" },
            { Language.English, "Refresh" },
            { Language.Turkish, "Yenile" },
            { Language.German, "Aktualisieren" }
        },
        ["ThisPC"] = new()
        {
            { Language.Ukrainian, "Цей ПК" },
            { Language.Russian, "Этот компьютер" },
            { Language.English, "This PC" },
            { Language.Turkish, "Bu Bilgisayar" },
            { Language.German, "Dieser PC" }
        },

        // === Tabs ===
        ["NewTab"] = new()
        {
            { Language.Ukrainian, "Нова вкладка" },
            { Language.Russian, "Новая вкладка" },
            { Language.English, "New Tab" },
            { Language.Turkish, "Yeni Sekme" },
            { Language.German, "Neuer Tab" }
        },
        ["CloseTab"] = new()
        {
            { Language.Ukrainian, "Закрити вкладку" },
            { Language.Russian, "Закрыть вкладку" },
            { Language.English, "Close Tab" },
            { Language.Turkish, "Sekmeyi Kapat" },
            { Language.German, "Tab schließen" }
        },
        ["NewWindow"] = new()
        {
            { Language.Ukrainian, "Нове вікно" },
            { Language.Russian, "Новое окно" },
            { Language.English, "New Window" },
            { Language.Turkish, "Yeni Pencere" },
            { Language.German, "Neues Fenster" }
        },

        // === View modes ===
        ["ListView"] = new()
        {
            { Language.Ukrainian, "Список" },
            { Language.Russian, "Список" },
            { Language.English, "List View" },
            { Language.Turkish, "Liste Görünümü" },
            { Language.German, "Listenansicht" }
        },
        ["GridView"] = new()
        {
            { Language.Ukrainian, "Сітка" },
            { Language.Russian, "Сетка" },
            { Language.English, "Grid View" },
            { Language.Turkish, "Izgara Görünümü" },
            { Language.German, "Rasteransicht" }
        },

        // === Quick access ===
        ["QuickAccess"] = new()
        {
            { Language.Ukrainian, "Швидкий доступ" },
            { Language.Russian, "Быстрый доступ" },
            { Language.English, "Quick Access" },
            { Language.Turkish, "Hızlı Erişim" },
            { Language.German, "Schnellzugriff" }
        },
        ["Desktop"] = new()
        {
            { Language.Ukrainian, "Робочий стіл" },
            { Language.Russian, "Рабочий стол" },
            { Language.English, "Desktop" },
            { Language.Turkish, "Masaüstü" },
            { Language.German, "Desktop" }
        },
        ["Documents"] = new()
        {
            { Language.Ukrainian, "Документи" },
            { Language.Russian, "Документы" },
            { Language.English, "Documents" },
            { Language.Turkish, "Belgeler" },
            { Language.German, "Dokumente" }
        },
        ["Downloads"] = new()
        {
            { Language.Ukrainian, "Завантаження" },
            { Language.Russian, "Загрузки" },
            { Language.English, "Downloads" },
            { Language.Turkish, "İndirilenler" },
            { Language.German, "Downloads" }
        },
        ["Pictures"] = new()
        {
            { Language.Ukrainian, "Зображення" },
            { Language.Russian, "Изображения" },
            { Language.English, "Pictures" },
            { Language.Turkish, "Resimler" },
            { Language.German, "Bilder" }
        },
        ["Music"] = new()
        {
            { Language.Ukrainian, "Музика" },
            { Language.Russian, "Музыка" },
            { Language.English, "Music" },
            { Language.Turkish, "Müzik" },
            { Language.German, "Musik" }
        },
        ["Videos"] = new()
        {
            { Language.Ukrainian, "Відео" },
            { Language.Russian, "Видео" },
            { Language.English, "Videos" },
            { Language.Turkish, "Videolar" },
            { Language.German, "Videos" }
        },

        // === Status bar ===
        ["Items"] = new()
        {
            { Language.Ukrainian, "об'єктів" },
            { Language.Russian, "объектов" },
            { Language.English, "items" },
            { Language.Turkish, "öğe" },
            { Language.German, "Elemente" }
        },
        ["Selected"] = new()
        {
            { Language.Ukrainian, "вибрано" },
            { Language.Russian, "выбрано" },
            { Language.English, "selected" },
            { Language.Turkish, "seçili" },
            { Language.German, "ausgewählt" }
        },
        ["Drives"] = new()
        {
            { Language.Ukrainian, "дисків" },
            { Language.Russian, "дисков" },
            { Language.English, "drives" },
            { Language.Turkish, "sürücü" },
            { Language.German, "Laufwerke" }
        },
        ["FreeSpace"] = new()
        {
            { Language.Ukrainian, "Вільно" },
            { Language.Russian, "Свободно" },
            { Language.English, "Free" },
            { Language.Turkish, "Boş" },
            { Language.German, "Frei" }
        },
        ["Of"] = new()
        {
            { Language.Ukrainian, "з" },
            { Language.Russian, "из" },
            { Language.English, "of" },
            { Language.Turkish, "/" },
            { Language.German, "von" }
        },

        // === Search ===
        ["Search"] = new()
        {
            { Language.Ukrainian, "Пошук" },
            { Language.Russian, "Поиск" },
            { Language.English, "Search" },
            { Language.Turkish, "Ara" },
            { Language.German, "Suche" }
        },
        ["SearchPlaceholder"] = new()
        {
            { Language.Ukrainian, "Пошук файлів..." },
            { Language.Russian, "Поиск файлов..." },
            { Language.English, "Search files..." },
            { Language.Turkish, "Dosya ara..." },
            { Language.German, "Dateien suchen..." }
        },

        // === Context menu ===
        ["Open"] = new()
        {
            { Language.Ukrainian, "Відкрити" },
            { Language.Russian, "Открыть" },
            { Language.English, "Open" },
            { Language.Turkish, "Aç" },
            { Language.German, "Öffnen" }
        },
        ["OpenInNewTab"] = new()
        {
            { Language.Ukrainian, "Відкрити в новій вкладці" },
            { Language.Russian, "Открыть в новой вкладке" },
            { Language.English, "Open in New Tab" },
            { Language.Turkish, "Yeni Sekmede Aç" },
            { Language.German, "In neuem Tab öffnen" }
        },
        ["Copy"] = new()
        {
            { Language.Ukrainian, "Копіювати" },
            { Language.Russian, "Копировать" },
            { Language.English, "Copy" },
            { Language.Turkish, "Kopyala" },
            { Language.German, "Kopieren" }
        },
        ["Cut"] = new()
        {
            { Language.Ukrainian, "Вирізати" },
            { Language.Russian, "Вырезать" },
            { Language.English, "Cut" },
            { Language.Turkish, "Kes" },
            { Language.German, "Ausschneiden" }
        },
        ["Paste"] = new()
        {
            { Language.Ukrainian, "Вставити" },
            { Language.Russian, "Вставить" },
            { Language.English, "Paste" },
            { Language.Turkish, "Yapıştır" },
            { Language.German, "Einfügen" }
        },
        ["Delete"] = new()
        {
            { Language.Ukrainian, "Видалити" },
            { Language.Russian, "Удалить" },
            { Language.English, "Delete" },
            { Language.Turkish, "Sil" },
            { Language.German, "Löschen" }
        },
        ["Rename"] = new()
        {
            { Language.Ukrainian, "Перейменувати" },
            { Language.Russian, "Переименовать" },
            { Language.English, "Rename" },
            { Language.Turkish, "Yeniden Adlandır" },
            { Language.German, "Umbenennen" }
        },
        ["Properties"] = new()
        {
            { Language.Ukrainian, "Властивості" },
            { Language.Russian, "Свойства" },
            { Language.English, "Properties" },
            { Language.Turkish, "Özellikler" },
            { Language.German, "Eigenschaften" }
        },

        // === Column headers ===
        ["Name"] = new()
        {
            { Language.Ukrainian, "Ім'я" },
            { Language.Russian, "Имя" },
            { Language.English, "Name" },
            { Language.Turkish, "Ad" },
            { Language.German, "Name" }
        },
        ["DateModified"] = new()
        {
            { Language.Ukrainian, "Дата зміни" },
            { Language.Russian, "Дата изменения" },
            { Language.English, "Date Modified" },
            { Language.Turkish, "Değiştirilme Tarihi" },
            { Language.German, "Änderungsdatum" }
        },
        ["Type"] = new()
        {
            { Language.Ukrainian, "Тип" },
            { Language.Russian, "Тип" },
            { Language.English, "Type" },
            { Language.Turkish, "Tür" },
            { Language.German, "Typ" }
        },
        ["Size"] = new()
        {
            { Language.Ukrainian, "Розмір" },
            { Language.Russian, "Размер" },
            { Language.English, "Size" },
            { Language.Turkish, "Boyut" },
            { Language.German, "Größe" }
        },

        // === Empty folder ===
        ["EmptyFolder"] = new()
        {
            { Language.Ukrainian, "Ця папка порожня" },
            { Language.Russian, "Эта папка пуста" },
            { Language.English, "This folder is empty" },
            { Language.Turkish, "Bu klasör boş" },
            { Language.German, "Dieser Ordner ist leer" }
        },

        // === Settings sections ===
        ["AboutApp"] = new()
        {
            { Language.Ukrainian, "Про додаток" },
            { Language.Russian, "О приложении" },
            { Language.English, "About" },
            { Language.Turkish, "Hakkında" },
            { Language.German, "Über" }
        },
        ["LanguageSettings"] = new()
        {
            { Language.Ukrainian, "Мова інтерфейсу" },
            { Language.Russian, "Язык интерфейса" },
            { Language.English, "Interface Language" },
            { Language.Turkish, "Arayüz Dili" },
            { Language.German, "Oberflächensprache" }
        },
        ["SelectLanguage"] = new()
        {
            { Language.Ukrainian, "Оберіть мову" },
            { Language.Russian, "Выберите язык" },
            { Language.English, "Select Language" },
            { Language.Turkish, "Dil Seçin" },
            { Language.German, "Sprache wählen" }
        },
        ["Version"] = new()
        {
            { Language.Ukrainian, "Версія" },
            { Language.Russian, "Версия" },
            { Language.English, "Version" },
            { Language.Turkish, "Sürüm" },
            { Language.German, "Version" }
        },
        ["Developer"] = new()
        {
            { Language.Ukrainian, "Розробник" },
            { Language.Russian, "Разработчик" },
            { Language.English, "Developer" },
            { Language.Turkish, "Geliştirici" },
            { Language.German, "Entwickler" }
        },
        ["AppDescription"] = new()
        {
            { Language.Ukrainian, "Сучасний файловий менеджер для Windows з підтримкою вкладок та розширеними можливостями." },
            { Language.Russian, "Современный файловый менеджер для Windows с поддержкой вкладок и расширенными возможностями." },
            { Language.English, "Modern file manager for Windows with tabs support and advanced features." },
            { Language.Turkish, "Sekmeler ve gelişmiş özellikler desteğine sahip Windows için modern dosya yöneticisi." },
            { Language.German, "Moderner Dateimanager für Windows mit Tab-Unterstützung und erweiterten Funktionen." }
        },
        ["Close"] = new()
        {
            { Language.Ukrainian, "Закрити" },
            { Language.Russian, "Закрыть" },
            { Language.English, "Close" },
            { Language.Turkish, "Kapat" },
            { Language.German, "Schließen" }
        },
        ["LanguageChangeNote"] = new()
        {
            { Language.Ukrainian, "Зміна мови застосовується миттєво" },
            { Language.Russian, "Изменение языка применяется мгновенно" },
            { Language.English, "Language change applies instantly" },
            { Language.Turkish, "Dil değişikliği anında uygulanır" },
            { Language.German, "Sprachänderung wird sofort angewendet" }
        },

        // === Sorting ===
        ["SortBy"] = new()
        {
            { Language.Ukrainian, "Сортувати за" },
            { Language.Russian, "Сортировать по" },
            { Language.English, "Sort by" },
            { Language.Turkish, "Sırala" },
            { Language.German, "Sortieren nach" }
        },
        ["Ascending"] = new()
        {
            { Language.Ukrainian, "За зростанням" },
            { Language.Russian, "По возрастанию" },
            { Language.English, "Ascending" },
            { Language.Turkish, "Artan" },
            { Language.German, "Aufsteigend" }
        },
        ["Descending"] = new()
        {
            { Language.Ukrainian, "За спаданням" },
            { Language.Russian, "По убыванию" },
            { Language.English, "Descending" },
            { Language.Turkish, "Azalan" },
            { Language.German, "Absteigend" }
        },

        // === Folder types ===
        ["Folder"] = new()
        {
            { Language.Ukrainian, "Папка" },
            { Language.Russian, "Папка" },
            { Language.English, "Folder" },
            { Language.Turkish, "Klasör" },
            { Language.German, "Ordner" }
        },
        ["File"] = new()
        {
            { Language.Ukrainian, "Файл" },
            { Language.Russian, "Файл" },
            { Language.English, "File" },
            { Language.Turkish, "Dosya" },
            { Language.German, "Datei" }
        },

        // === Image preview ===
        ["ImagePreview"] = new()
        {
            { Language.Ukrainian, "Перегляд зображення" },
            { Language.Russian, "Просмотр изображения" },
            { Language.English, "Image Preview" },
            { Language.Turkish, "Resim Önizleme" },
            { Language.German, "Bildvorschau" }
        },
        ["ZoomIn"] = new()
        {
            { Language.Ukrainian, "Збільшити" },
            { Language.Russian, "Увеличить" },
            { Language.English, "Zoom In" },
            { Language.Turkish, "Yakınlaştır" },
            { Language.German, "Vergrößern" }
        },
        ["ZoomOut"] = new()
        {
            { Language.Ukrainian, "Зменшити" },
            { Language.Russian, "Уменьшить" },
            { Language.English, "Zoom Out" },
            { Language.Turkish, "Uzaklaştır" },
            { Language.German, "Verkleinern" }
        },
        ["PreviousImage"] = new()
        {
            { Language.Ukrainian, "Попереднє зображення" },
            { Language.Russian, "Предыдущее изображение" },
            { Language.English, "Previous Image" },
            { Language.Turkish, "Önceki Resim" },
            { Language.German, "Vorheriges Bild" }
        },
        ["NextImage"] = new()
        {
            { Language.Ukrainian, "Наступне зображення" },
            { Language.Russian, "Следующее изображение" },
            { Language.English, "Next Image" },
            { Language.Turkish, "Sonraki Resim" },
            { Language.German, "Nächstes Bild" }
        },

        // === Status bar ===
        ["Ready"] = new()
        {
            { Language.Ukrainian, "Готово" },
            { Language.Russian, "Готово" },
            { Language.English, "Ready" },
            { Language.Turkish, "Hazır" },
            { Language.German, "Bereit" }
        },
        ["DevicesAndDrives"] = new()
        {
            { Language.Ukrainian, "Пристрої та диски" },
            { Language.Russian, "Устройства и диски" },
            { Language.English, "Devices and Drives" },
            { Language.Turkish, "Aygıtlar ve Sürücüler" },
            { Language.German, "Geräte und Laufwerke" }
        },
        ["DragFilesHere"] = new()
        {
            { Language.Ukrainian, "Перетягніть файли сюди або створіть нову папку" },
            { Language.Russian, "Перетащите файлы сюда или создайте новую папку" },
            { Language.English, "Drag files here or create a new folder" },
            { Language.Turkish, "Dosyaları buraya sürükleyin veya yeni bir klasör oluşturun" },
            { Language.German, "Dateien hierher ziehen oder neuen Ordner erstellen" }
        },
        ["Home"] = new()
        {
            { Language.Ukrainian, "Домашня" },
            { Language.Russian, "Домой" },
            { Language.English, "Home" },
            { Language.Turkish, "Ana Sayfa" },
            { Language.German, "Startseite" }
        },
        ["LocalDisk"] = new()
        {
            { Language.Ukrainian, "Локальний диск" },
            { Language.Russian, "Локальный диск" },
            { Language.English, "Local Disk" },
            { Language.Turkish, "Yerel Disk" },
            { Language.German, "Lokaler Datenträger" }
        },
        ["RemovableDisk"] = new()
        {
            { Language.Ukrainian, "Знімний диск" },
            { Language.Russian, "Съёмный диск" },
            { Language.English, "Removable Disk" },
            { Language.Turkish, "Çıkarılabilir Disk" },
            { Language.German, "Wechseldatenträger" }
        },
        ["NetworkDrive"] = new()
        {
            { Language.Ukrainian, "Мережевий диск" },
            { Language.Russian, "Сетевой диск" },
            { Language.English, "Network Drive" },
            { Language.Turkish, "Ağ Sürücüsü" },
            { Language.German, "Netzlaufwerk" }
        },
        ["CDDrive"] = new()
        {
            { Language.Ukrainian, "CD/DVD диск" },
            { Language.Russian, "CD/DVD диск" },
            { Language.English, "CD/DVD Drive" },
            { Language.Turkish, "CD/DVD Sürücü" },
            { Language.German, "CD/DVD-Laufwerk" }
        },
        ["RAMDisk"] = new()
        {
            { Language.Ukrainian, "RAM-диск" },
            { Language.Russian, "RAM-диск" },
            { Language.English, "RAM Disk" },
            { Language.Turkish, "RAM Disk" },
            { Language.German, "RAM-Datenträger" }
        },
        ["UnknownDrive"] = new()
        {
            { Language.Ukrainian, "Диск" },
            { Language.Russian, "Диск" },
            { Language.English, "Drive" },
            { Language.Turkish, "Sürücü" },
            { Language.German, "Laufwerk" }
        },
        ["Used"] = new()
        {
            { Language.Ukrainian, "використано" },
            { Language.Russian, "использовано" },
            { Language.English, "used" },
            { Language.Turkish, "kullanıldı" },
            { Language.German, "belegt" }
        }
    };

    #endregion
}
