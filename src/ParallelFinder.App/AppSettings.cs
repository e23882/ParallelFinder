using System.Diagnostics;
using System.Text.Json;

namespace ParallelFinder.App;

/// <summary>記住上次的搜尋條件（不含搜尋內容）。</summary>
public sealed record AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParallelFinder", "settings.json");

    public string Directory { get; init; } = "";
    public string FilePatterns { get; init; } = "";
    public string ExcludedFiles { get; init; } = "*.log";
    public string ExcludedDirectories { get; init; } = "";
    public bool CaseSensitive { get; init; }
    public bool WholeWord { get; init; }
    public bool UseRegex { get; init; }
    public bool IncludeSubdirectories { get; init; } = true;
    public bool SkipBinaryFiles { get; init; } = true;
    public int Threads { get; init; } = Environment.ProcessorCount;

    public static AppSettings Load(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning($"設定檔讀取失敗，改用預設值：{ex.Message}");
            return new AppSettings();
        }
    }

    public void Save(string path)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"設定檔儲存失敗：{ex.Message}");
        }
    }
}
