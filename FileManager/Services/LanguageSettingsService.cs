using System;
using System.IO;
using System.Runtime.Versioning;
using LiteDB;

namespace FileManager.Services;

/// <summary>
/// Сервіс для зберігання налаштувань мови інтерфейсу в окремій базі даних LiteDB.
/// Зберігається в папці AppData для ізоляції від основної БД.
/// </summary>
[SupportedOSPlatform("windows")]
public class LanguageSettingsService : IDisposable
{
    private const string SettingsFolder = "FileManagerData";
    private const string SettingsFileName = "language_settings.db";
    private const string CollectionName = "language_settings";
    
    private readonly string _settingsPath;
    private readonly string _dataFolder;
    private LiteDatabase? _database;
    private bool _disposed;

    private static LanguageSettingsService? _instance;
    
    /// <summary>
    /// Singleton інстанс сервісу
    /// </summary>
    public static LanguageSettingsService Instance => _instance ??= new LanguageSettingsService();

    private LanguageSettingsService()
    {
        // Визначаємо шлях до папки даних у AppData користувача
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _dataFolder = Path.Combine(appDataPath, SettingsFolder);
        
        // Створюємо папку якщо не існує
        Directory.CreateDirectory(_dataFolder);
        
        _settingsPath = Path.Combine(_dataFolder, SettingsFileName);
        
        InitializeDatabase();
    }

    /// <summary>
    /// Ініціалізує базу даних з обробкою помилок
    /// </summary>
    private void InitializeDatabase()
    {
        try
        {
            // Перевіряємо чи файл існує і чи він не пошкоджений
            if (File.Exists(_settingsPath))
            {
                try
                {
                    OpenDatabase();
                    ValidateDatabase();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Language settings database validation failed: {ex.Message}");
                    HandleCorruptedDatabase();
                }
            }
            else
            {
                // Створюємо нову БД
                CreateNewDatabase();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error initializing language settings database: {ex.Message}");
            // Якщо все інше не спрацювало - спробуємо створити нову БД
            try
            {
                HandleCorruptedDatabase();
            }
            catch
            {
                // Ігноруємо - програма працюватиме з мовою за замовчуванням
            }
        }
    }

    /// <summary>
    /// Відкриває існуючу базу даних
    /// </summary>
    private void OpenDatabase()
    {
        var connectionString = new ConnectionString
        {
            Filename = _settingsPath,
            Connection = ConnectionType.Shared
        };

        _database = new LiteDatabase(connectionString);
    }

    /// <summary>
    /// Створює нову базу даних
    /// </summary>
    private void CreateNewDatabase()
    {
        try
        {
            var connectionString = new ConnectionString
            {
                Filename = _settingsPath,
                Connection = ConnectionType.Shared
            };

            _database = new LiteDatabase(connectionString);
            
            // Створюємо колекцію та індекс
            var collection = _database.GetCollection<LanguageSetting>(CollectionName);
            collection.EnsureIndex(x => x.Key);
            
            System.Diagnostics.Debug.WriteLine($"Created new language settings database at: {_settingsPath}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error creating new language database: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Перевіряє чи БД функціонує правильно
    /// </summary>
    private void ValidateDatabase()
    {
        try
        {
            // Спробуємо отримати колекцію для перевірки
            var collection = _database?.GetCollection<LanguageSetting>(CollectionName);
            _ = collection?.Count();
        }
        catch (Exception ex)
        {
            throw new LiteException(0, $"Database validation failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Обробляє пошкоджену БД - видаляє та створює нову
    /// </summary>
    private void HandleCorruptedDatabase()
    {
        try
        {
            // Закриваємо поточне з'єднання
            _database?.Dispose();
            _database = null;

            // Архівуємо або видаляємо пошкоджену БД
            if (File.Exists(_settingsPath))
            {
                var corruptedPath = Path.Combine(_dataFolder, $"corrupted_language_{DateTime.Now:yyyyMMdd_HHmmss}.db");
                try
                {
                    File.Move(_settingsPath, corruptedPath);
                    System.Diagnostics.Debug.WriteLine($"Moved corrupted language database to: {corruptedPath}");
                }
                catch
                {
                    // Якщо не вдалося перемістити - видаляємо
                    try
                    {
                        File.Delete(_settingsPath);
                    }
                    catch (Exception delEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error deleting corrupted database: {delEx.Message}");
                    }
                }
            }

            // Видаляємо супутні файли LiteDB (журнал тощо)
            CleanupDatabaseFiles();

            // Створюємо нову БД
            CreateNewDatabase();
            
            System.Diagnostics.Debug.WriteLine("Created new language settings database after corruption");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to handle corrupted language database: {ex.Message}");
        }
    }

    /// <summary>
    /// Видаляє супутні файли бази даних (журнали, тимчасові файли)
    /// </summary>
    private void CleanupDatabaseFiles()
    {
        try
        {
            var baseName = Path.GetFileNameWithoutExtension(SettingsFileName);
            var directory = _dataFolder;

            // Видаляємо журнал та інші супутні файли
            var relatedFiles = new[]
            {
                $"{baseName}-log",
                $"{baseName}.db-journal",
                $"{baseName}.db-wal",
                $"{baseName}.db-shm"
            };

            foreach (var fileName in relatedFiles)
            {
                var filePath = Path.Combine(directory, fileName);
                if (File.Exists(filePath))
                {
                    try
                    {
                        File.Delete(filePath);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error deleting {fileName}: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error cleaning up database files: {ex.Message}");
        }
    }

    /// <summary>
    /// Зберігає обрану мову інтерфейсу
    /// </summary>
    /// <param name="language">Мова для збереження</param>
    public void SaveLanguage(Language language)
    {
        if (_database == null)
        {
            // Спробуємо повторно ініціалізувати БД
            try
            {
                InitializeDatabase();
            }
            catch
            {
                return; // Не вдалося - ігноруємо
            }
        }

        try
        {
            var collection = _database!.GetCollection<LanguageSetting>(CollectionName);
            var existing = collection.FindOne(s => s.Key == "CurrentLanguage");
            
            if (existing != null)
            {
                existing.Value = language.ToString();
                existing.UpdatedAt = DateTime.Now;
                collection.Update(existing);
            }
            else
            {
                collection.Insert(new LanguageSetting
                {
                    Key = "CurrentLanguage",
                    Value = language.ToString(),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
            }
            
            System.Diagnostics.Debug.WriteLine($"Language saved: {language}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving language: {ex.Message}");
            // Спробуємо відновити БД та зберегти знову
            try
            {
                HandleCorruptedDatabase();
                SaveLanguage(language);
            }
            catch
            {
                // Ігноруємо - програма продовжить працювати
            }
        }
    }

    /// <summary>
    /// Завантажує збережену мову інтерфейсу
    /// </summary>
    /// <returns>Збережена мова або null якщо не знайдено</returns>
    public Language? LoadLanguage()
    {
        if (_database == null)
        {
            // Спробуємо повторно ініціалізувати БД
            try
            {
                InitializeDatabase();
            }
            catch
            {
                return null;
            }
        }

        try
        {
            var collection = _database!.GetCollection<LanguageSetting>(CollectionName);
            var setting = collection.FindOne(s => s.Key == "CurrentLanguage");
            
            if (setting != null && Enum.TryParse<Language>(setting.Value, out var language))
            {
                System.Diagnostics.Debug.WriteLine($"Language loaded: {language}");
                return language;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading language: {ex.Message}");
            // Спробуємо відновити БД
            try
            {
                HandleCorruptedDatabase();
            }
            catch
            {
                // Ігноруємо
            }
        }

        return null;
    }

    /// <summary>
    /// Перевіряє чи база даних доступна та працює
    /// </summary>
    public bool IsDatabaseAvailable()
    {
        try
        {
            if (_database == null) return false;
            
            var collection = _database.GetCollection<LanguageSetting>(CollectionName);
            _ = collection.Count();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Примусово відновлює базу даних
    /// </summary>
    public void RepairDatabase()
    {
        HandleCorruptedDatabase();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _database?.Dispose();
                _database = null;
            }
            _disposed = true;
        }
    }

    ~LanguageSettingsService()
    {
        Dispose(false);
    }
}

/// <summary>
/// Модель для зберігання налаштувань мови
/// </summary>
public class LanguageSetting
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
