using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace GorevAsistani;

/// <summary>
/// Verinin tek sahibi. %APPDATA%\GorevAsistani\data.json içine atomik olarak yazar.
/// </summary>
public static class Store
{
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GorevAsistani");

    public static string FilePath => Path.Combine(Folder, "data.json");
    public static string BackupsFolder => Path.Combine(Folder, "yedekler");
    private static string TempPath => Path.Combine(Folder, "data.tmp");
    private static string BackupPath => Path.Combine(Folder, "data.bak");

    public static AppData Data { get; private set; } = new();

    /// <summary>
    /// Load() çağrılmadan hiçbir kaydetme yapılmaz. Bu olmadan, tek-örnek kontrolüne
    /// takılıp hemen kapanan ikinci bir kopya boş veriyi diske yazıp her şeyi siliyordu.
    /// </summary>
    private static bool _loaded;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static DispatcherTimer? _debounce;

    public static event Action? Changed;

    public static void Load()
    {
        Directory.CreateDirectory(Folder);
        Data = ReadFrom(FilePath) ?? ReadFrom(BackupPath) ?? new AppData();
        Data.Settings.Normalize();
        _loaded = true;
        TakeDailySnapshot();
    }

    private static AppData? ReadFrom(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonSerializer.Deserialize<AppData>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Kısa gecikmeli kaydetme — hızlı arka arkaya değişikliklerde diski yormaz.</summary>
    public static void SaveSoon()
    {
        if (!_loaded) return;
        Changed?.Invoke();
        _debounce ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _debounce.Tick -= OnDebounceTick;
        _debounce.Tick += OnDebounceTick;
        _debounce.Stop();
        _debounce.Start();
    }

    private static void OnDebounceTick(object? s, EventArgs e)
    {
        _debounce!.Stop();
        SaveNow();
    }

    public static void SaveNow()
    {
        if (!_loaded)
        {
            Log("Kaydetme atlandı: veri henüz yüklenmemişti (boş yazma önlendi).");
            return;
        }

        try
        {
            Directory.CreateDirectory(Folder);
            var json = JsonSerializer.Serialize(Data, JsonOpts);
            File.WriteAllText(TempPath, json, new UTF8Encoding(false));

            if (File.Exists(FilePath))
            {
                try { File.Copy(FilePath, BackupPath, true); } catch { /* yedek şart değil */ }
                File.Delete(FilePath);
            }
            File.Move(TempPath, FilePath);
        }
        catch (Exception ex)
        {
            Log("Kaydetme hatası: " + ex);
        }
    }

    /// <summary>
    /// Her gün ilk açılışta o günkü veriyi ayrı bir dosyaya kopyalar. Hiçbir yedek silinmez.
    /// Kaza sonucu silinen görevler böylece geri alınabilir.
    /// </summary>
    private static void TakeDailySnapshot()
    {
        try
        {
            if (!File.Exists(FilePath) || Data.Tasks.Count == 0) return;
            Directory.CreateDirectory(BackupsFolder);

            var dst = Path.Combine(BackupsFolder, $"data-{DateTime.Today:yyyy-MM-dd}.json");
            if (!File.Exists(dst)) File.Copy(FilePath, dst);
            // Eski yedekler asla silinmez; dosyalar birkaç KB, yıllarca birikse sorun olmaz.
        }
        catch (Exception ex)
        {
            Log("Günlük yedek alınamadı: " + ex.Message);
        }
    }

    public static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, "log.txt"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}{Environment.NewLine}", Encoding.UTF8);
        }
        catch { }
    }
}
