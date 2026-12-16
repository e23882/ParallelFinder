using System.IO.Enumeration;

namespace ParallelFinder.Core;

/// <summary>逐一列出目錄下符合篩選的檔案。無權限的目錄會記錄下來並繼續。</summary>
internal sealed class FileWalker(SearchOptions options, SearchProgress progress)
{
    private static readonly EnumerationOptions SingleLevel = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0, // 隱藏檔也要搜尋
    };

    private readonly string[] _patterns = SplitList(options.FilePatterns);
    private readonly string[] _excludedFiles = SplitList(options.ExcludedFiles);
    private readonly string[] _excludedDirectories = SplitList(options.ExcludedDirectories);

    public IEnumerable<string> EnumerateFiles(CancellationToken cancellationToken)
    {
        var pending = new Stack<string>([Path.GetFullPath(options.Directory)]);
        while (pending.TryPop(out var directory))
        {
            foreach (var (path, isDirectory) in ReadDirectory(directory, cancellationToken))
            {
                if (cancellationToken.IsCancellationRequested) yield break;
                if (isDirectory) pending.Push(path);
                else yield return path;
            }
        }
    }

    private List<(string Path, bool IsDirectory)> ReadDirectory(string directory, CancellationToken cancellationToken)
    {
        var entries = new List<(string, bool)>();
        try
        {
            var source = new FileSystemEnumerable<(string, bool)>(
                directory, (ref e) => (e.ToFullPath(), e.IsDirectory), SingleLevel)
            {
                ShouldIncludePredicate = (ref e) => e.IsDirectory ? ShouldEnter(ref e) : MatchesPattern(e.FileName),
            };
            foreach (var entry in source)
            {
                if (cancellationToken.IsCancellationRequested) break;
                entries.Add(entry);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            progress.AddError(directory, ex.Message);
        }
        return entries;
    }

    private bool ShouldEnter(ref FileSystemEntry entry)
    {
        // 不進入 junction / symlink，避免無限迴圈與重複結果
        if (!options.IncludeSubdirectories || (entry.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        return !MatchesAny(_excludedDirectories, entry.FileName);
    }

    private bool MatchesPattern(ReadOnlySpan<char> fileName)
    {
        return !MatchesAny(_excludedFiles, fileName) && (_patterns.Length == 0 || MatchesAny(_patterns, fileName));
    }

    private static bool MatchesAny(string[] patterns, ReadOnlySpan<char> name)
    {
        foreach (var pattern in patterns)
            if (pattern == "*.*" || FileSystemName.MatchesSimpleExpression(pattern, name)) return true;
        return false;
    }

    private static string[] SplitList(string list) =>
        list.Split(['|', ';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
