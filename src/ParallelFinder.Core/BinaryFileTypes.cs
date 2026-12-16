namespace ParallelFinder.Core;

/// <summary>
/// 從副檔名就能確定是二進位的檔案。防毒軟體會在開檔時掃描，開啟一個檔案常要數十毫秒，
/// 遠比讀取與比對更久，所以不必開啟就能略過的檔案要先排除。
/// 只列出不可能是純文字的類型；例如 .xls 可能其實是 HTML 或 CSV，仍要看內容判斷。
/// </summary>
internal static class BinaryFileTypes
{
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> Extensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // 程式與編譯產物
            ".dll", ".exe", ".pdb", ".so", ".dylib", ".a", ".lib", ".winmd", ".pyc", ".pyd", ".class", ".ocx",
            // 壓縮檔與安裝檔
            ".zip", ".7z", ".rar", ".gz", ".tgz", ".bz2", ".xz", ".cab", ".msi", ".jar", ".nupkg", ".snupkg", ".vsix",
            // 圖片、影音、字型
            ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".webp", ".mp3", ".mp4", ".avi", ".mov", ".mkv",
            ".ttf", ".otf", ".woff", ".woff2",
            // 壓縮格式的文件
            ".docx", ".xlsx", ".xlsm", ".pptx",
        }.GetAlternateLookup<ReadOnlySpan<char>>();

    public static bool Contains(string path) => Extensions.Contains(Path.GetExtension(path.AsSpan()));
}
