using System.Diagnostics;
using Microsoft.Win32;

namespace ParallelFinder.App;

/// <summary>開啟檔案總管與 Notepad++。</summary>
internal static class ShellLauncher
{
    private const string NotepadPlusPlusExe = "notepad++.exe";

    /// <summary>開啟所在目錄並選取檔案。</summary>
    public static void RevealInExplorer(string filePath)
    {
        // 檔案可能在搜尋後被刪除，此時改開目錄
        var arguments = File.Exists(filePath) ? $"/select,\"{filePath}\"" : $"\"{Path.GetDirectoryName(filePath)}\"";
        Process.Start(new ProcessStartInfo("explorer.exe", arguments))?.Dispose();
    }

    /// <exception cref="FileNotFoundException">找不到 Notepad++ 或檔案已不存在。</exception>
    public static void OpenInNotepadPlusPlus(string filePath, long lineNumber, int column)
    {
        if (!File.Exists(filePath)) throw new FileNotFoundException($"檔案已不存在：{filePath}");
        var executable = FindNotepadPlusPlus() ?? throw new FileNotFoundException("找不到 Notepad++。");
        Process.Start(new ProcessStartInfo(executable, $"-n{lineNumber} -c{column} \"{filePath}\""))?.Dispose();
    }

    private static string? FindNotepadPlusPlus()
    {
        var registered = Registry.GetValue(
            $@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{NotepadPlusPlusExe}", "", null) as string;
        string?[] candidates =
        [
            registered,
            InProgramFiles(Environment.SpecialFolder.ProgramFiles),
            InProgramFiles(Environment.SpecialFolder.ProgramFilesX86),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    private static string InProgramFiles(Environment.SpecialFolder folder) =>
        Path.Combine(Environment.GetFolderPath(folder), "Notepad++", NotepadPlusPlusExe);
}
