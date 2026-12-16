using System.Text;

namespace ParallelFinder.Tests;

public sealed class TempDirectory : IDisposable
{
    static TempDirectory() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static Encoding Big5 => Encoding.GetEncoding(950);

    public string Root { get; } = Directory.CreateTempSubdirectory("ParallelFinder.").FullName;

    public string Write(string relativePath, string content, Encoding? encoding = null)
    {
        var encoder = encoding ?? new UTF8Encoding(false);
        return WriteBytes(relativePath, [.. encoder.GetPreamble(), .. encoder.GetBytes(content)]);
    }

    public string WriteBytes(string relativePath, byte[] content)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
