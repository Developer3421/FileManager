using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using FileManager.Models;
using LiteDB;

namespace FileManager.Services;

/// <summary>
/// Сервіс бази даних LiteDB з AES шифруванням та захистом ключа через Windows DPAPI.
/// Підтримує автоматичне відновлення при пошкодженні та ротацію БД при переповненні.
/// </summary>
[SupportedOSPlatform("windows")]
public class DatabaseService : IDisposable
{
    private const string DatabaseFolder = "FileManagerData";
    private const string DatabaseFileName = "filemanager.db";
    private const string KeyFileName = "db.key";
    private const long MaxDatabaseSizeBytes = 100 * 1024 * 1024; // 100 MB max size
    private const int MaxDatabaseFiles = 5; // Keep max 5 database files

    private readonly string _databasePath;
    private readonly string _keyPath;
    private readonly string _dataFolder;
    private LiteDatabase? _database;
    private bool _disposed;

    public DatabaseService()
    {
        // Визначаємо шлях до папки даних у AppData користувача
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _dataFolder = Path.Combine(appDataPath, DatabaseFolder);
        
        // Створюємо папку якщо не існує
        Directory.CreateDirectory(_dataFolder);
        
        _keyPath = Path.Combine(_dataFolder, KeyFileName);
        _databasePath = GetCurrentDatabasePath();
        
        InitializeDatabase();
    }

    /// <summary>
    /// Отримує шлях до поточного активного файлу БД
    /// </summary>
    private string GetCurrentDatabasePath()
    {
        var basePath = Path.Combine(_dataFolder, DatabaseFileName);
        
        // Шукаємо існуючий файл БД який можна використовувати
        if (File.Exists(basePath))
        {
            var fileInfo = new FileInfo(basePath);
            if (fileInfo.Length < MaxDatabaseSizeBytes)
            {
                return basePath;
            }
            else
            {
                // БД переповнена - архівуємо та створюємо нову
                return RotateDatabase(basePath);
            }
        }
        
        return basePath;
    }

    /// <summary>
    /// Ротація БД при переповненні - архівує стару та створює нову
    /// </summary>
    private string RotateDatabase(string currentPath)
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var archivePath = Path.Combine(_dataFolder, $"filemanager_{timestamp}.db");
        
        try
        {
            // Закриваємо поточне з'єднання якщо є
            _database?.Dispose();
            _database = null;
            
            // Переміщуємо поточну БД в архів
            File.Move(currentPath, archivePath);
            
            // Видаляємо старі архіви якщо їх занадто багато
            CleanupOldDatabases();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error rotating database: {ex.Message}");
        }
        
        return currentPath;
    }

    /// <summary>
    /// Видаляє старі архівні файли БД
    /// </summary>
    private void CleanupOldDatabases()
    {
        try
        {
            var dbFiles = Directory.GetFiles(_dataFolder, "filemanager_*.db")
                .OrderByDescending(f => File.GetCreationTime(f))
                .Skip(MaxDatabaseFiles)
                .ToList();

            foreach (var file in dbFiles)
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error deleting old database {file}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error cleaning up old databases: {ex.Message}");
        }
    }

    /// <summary>
    /// Ініціалізує базу даних з обробкою помилок
    /// </summary>
    private void InitializeDatabase()
    {
        try
        {
            var password = GetOrCreateEncryptionKey();
            var connectionString = new ConnectionString
            {
                Filename = _databasePath,
                Password = password,
                Connection = ConnectionType.Shared
            };

            _database = new LiteDatabase(connectionString);
            
            // Перевіряємо чи БД працює
            ValidateDatabase();
        }
        catch (LiteException ex)
        {
            System.Diagnostics.Debug.WriteLine($"LiteDB error: {ex.Message}");
            HandleCorruptedDatabase();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Database initialization error: {ex.Message}");
            HandleCorruptedDatabase();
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
            _ = _database?.GetCollection<TabState>("tabs");
        }
        catch
        {
            throw new LiteException(0, "Database validation failed");
        }
    }

    /// <summary>
    /// Обробляє пошкоджену БД - видаляє та створює нову
    /// </summary>
    private void HandleCorruptedDatabase()
    {
        try
        {
            _database?.Dispose();
            _database = null;

            // Архівуємо пошкоджену БД
            if (File.Exists(_databasePath))
            {
                var corruptedPath = Path.Combine(_dataFolder, $"corrupted_{DateTime.Now:yyyyMMdd_HHmmss}.db");
                try
                {
                    File.Move(_databasePath, corruptedPath);
                }
                catch
                {
                    File.Delete(_databasePath);
                }
            }

            // Створюємо нову БД
            var password = GetOrCreateEncryptionKey();
            var connectionString = new ConnectionString
            {
                Filename = _databasePath,
                Password = password,
                Connection = ConnectionType.Shared
            };

            _database = new LiteDatabase(connectionString);
            
            System.Diagnostics.Debug.WriteLine("Created new database after corruption");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to handle corrupted database: {ex.Message}");
        }
    }

    /// <summary>
    /// Отримує або створює ключ шифрування, захищений Windows DPAPI
    /// </summary>
    private string GetOrCreateEncryptionKey()
    {
        try
        {
            if (File.Exists(_keyPath))
            {
                // Читаємо зашифрований ключ
                var encryptedKey = File.ReadAllBytes(_keyPath);
                var decryptedKey = ProtectedData.Unprotect(
                    encryptedKey, 
                    null, 
                    DataProtectionScope.CurrentUser
                );
                return Encoding.UTF8.GetString(decryptedKey);
            }
            else
            {
                // Генеруємо новий ключ
                var key = GenerateSecureKey();
                
                // Шифруємо та зберігаємо ключ через DPAPI
                var keyBytes = Encoding.UTF8.GetBytes(key);
                var encryptedKey = ProtectedData.Protect(
                    keyBytes, 
                    null, 
                    DataProtectionScope.CurrentUser
                );
                
                File.WriteAllBytes(_keyPath, encryptedKey);
                
                // Встановлюємо атрибути файлу як прихований
                File.SetAttributes(_keyPath, FileAttributes.Hidden);
                
                return key;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error with encryption key: {ex.Message}");
            // Якщо не вдалося - генеруємо тимчасовий ключ
            return GenerateSecureKey();
        }
    }

    /// <summary>
    /// Генерує криптографічно безпечний ключ
    /// </summary>
    private static string GenerateSecureKey()
    {
        var keyBytes = new byte[32]; // 256 біт
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(keyBytes);
        return Convert.ToBase64String(keyBytes);
    }

    /// <summary>
    /// Перевіряє та виконує ротацію БД якщо потрібно
    /// </summary>
    private void CheckAndRotateIfNeeded()
    {
        try
        {
            if (!File.Exists(_databasePath)) return;

            var fileInfo = new FileInfo(_databasePath);
            if (fileInfo.Length >= MaxDatabaseSizeBytes)
            {
                RotateDatabase(_databasePath);
                InitializeDatabase();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error checking database size: {ex.Message}");
        }
    }

    #region Tab State Management

    /// <summary>
    /// Зберігає стан вкладок
    /// </summary>
    public void SaveTabState(IEnumerable<FileManagerTabItem> tabs)
    {
        if (_database == null) return;

        try
        {
            CheckAndRotateIfNeeded();

            var collection = _database.GetCollection<TabState>("tabs");
            
            // Очищаємо попередній стан
            collection.DeleteAll();

            // Зберігаємо поточний стан
            var tabStates = tabs.Select((tab, index) => new TabState
            {
                Id = index + 1,
                Title = tab.Title,
                Path = tab.Path,
                IsActive = tab.IsActive,
                Order = index
            });

            collection.InsertBulk(tabStates);
            
            // Зберігаємо час останнього збереження
            SaveSetting("LastTabSave", DateTime.Now.ToString("O"));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving tab state: {ex.Message}");
        }
    }

    /// <summary>
    /// Завантажує стан вкладок
    /// </summary>
    public List<FileManagerTabItem> LoadTabState()
    {
        var result = new List<FileManagerTabItem>();
        
        if (_database == null) return result;

        try
        {
            var collection = _database.GetCollection<TabState>("tabs");
            var tabStates = collection.FindAll().OrderBy(t => t.Order).ToList();

            foreach (var state in tabStates)
            {
                result.Add(new FileManagerTabItem
                {
                    Title = state.Title,
                    Path = state.Path,
                    IsActive = state.IsActive
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading tab state: {ex.Message}");
        }

        return result;
    }

    #endregion

    #region Settings Management

    /// <summary>
    /// Зберігає налаштування
    /// </summary>
    public void SaveSetting(string key, string value)
    {
        if (_database == null) return;

        try
        {
            var collection = _database.GetCollection<AppSetting>("settings");
            var existing = collection.FindOne(s => s.Key == key);
            
            if (existing != null)
            {
                existing.Value = value;
                existing.UpdatedAt = DateTime.Now;
                collection.Update(existing);
            }
            else
            {
                collection.Insert(new AppSetting
                {
                    Key = key,
                    Value = value,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving setting {key}: {ex.Message}");
        }
    }

    /// <summary>
    /// Отримує налаштування
    /// </summary>
    public string? GetSetting(string key)
    {
        if (_database == null) return null;

        try
        {
            var collection = _database.GetCollection<AppSetting>("settings");
            var setting = collection.FindOne(s => s.Key == key);
            return setting?.Value;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting setting {key}: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region Recent Paths Management

    /// <summary>
    /// Зберігає нещодавно відкритий шлях
    /// </summary>
    public void AddRecentPath(string path)
    {
        if (_database == null || string.IsNullOrEmpty(path)) return;

        try
        {
            var collection = _database.GetCollection<RecentPath>("recent_paths");
            
            // Перевіряємо чи шлях вже існує
            var existing = collection.FindOne(r => r.Path == path);
            if (existing != null)
            {
                existing.AccessedAt = DateTime.Now;
                existing.AccessCount++;
                collection.Update(existing);
            }
            else
            {
                collection.Insert(new RecentPath
                {
                    Path = path,
                    AccessedAt = DateTime.Now,
                    AccessCount = 1
                });
            }

            // Обмежуємо кількість записів
            var oldRecords = collection.FindAll()
                .OrderByDescending(r => r.AccessedAt)
                .Skip(100)
                .ToList();

            foreach (var record in oldRecords)
            {
                collection.Delete(record.Id);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error adding recent path: {ex.Message}");
        }
    }

    /// <summary>
    /// Отримує нещодавно відкриті шляхи
    /// </summary>
    public List<string> GetRecentPaths(int count = 20)
    {
        if (_database == null) return new List<string>();

        try
        {
            var collection = _database.GetCollection<RecentPath>("recent_paths");
            return collection.FindAll()
                .OrderByDescending(r => r.AccessedAt)
                .Take(count)
                .Select(r => r.Path)
                .ToList();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting recent paths: {ex.Message}");
            return new List<string>();
        }
    }

    #endregion

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;

        if (disposing)
        {
            _database?.Dispose();
            _database = null;
        }

        _disposed = true;
    }

    ~DatabaseService()
    {
        Dispose(false);
    }
}

#region Database Models

/// <summary>
/// Модель для збереження стану вкладки
/// </summary>
public class TabState
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int Order { get; set; }
}

/// <summary>
/// Модель для збереження налаштувань
/// </summary>
public class AppSetting
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Модель для збереження нещодавно відкритих шляхів
/// </summary>
public class RecentPath
{
    public int Id { get; set; }
    public string Path { get; set; } = string.Empty;
    public DateTime AccessedAt { get; set; }
    public int AccessCount { get; set; }
}

#endregion
