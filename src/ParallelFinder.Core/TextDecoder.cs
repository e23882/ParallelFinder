using System.Text;
using System.Text.Unicode;

namespace ParallelFinder.Core;

/// <summary>判斷檔案編碼。支援 UTF-8、Big5（CP950）以及有 BOM 的 UTF-16 / UTF-32。</summary>
internal static class TextDecoder
{
    private const int Big5CodePage = 950;
    private const int BinaryProbeLength = 8192;
    private static readonly Encoding Big5 = CreateBig5();

    public static int Utf8BomLength(ReadOnlySpan<byte> head) =>
        head.StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;

    /// <summary>依 BOM 判斷 UTF-16 / UTF-32，不是則回傳 null。</summary>
    public static Encoding? DetectWideEncoding(ReadOnlySpan<byte> head)
    {
        // UTF-32 LE 的 BOM 開頭與 UTF-16 LE 相同，必須先檢查
        if (head.StartsWith(Encoding.UTF32.Preamble)) return Encoding.UTF32;
        if (head.StartsWith(Encoding.Unicode.Preamble)) return Encoding.Unicode;
        if (head.StartsWith(Encoding.BigEndianUnicode.Preamble)) return Encoding.BigEndianUnicode;
        return null;
    }

    public static bool LooksBinary(ReadOnlySpan<byte> head) =>
        head[..Math.Min(head.Length, BinaryProbeLength)].Contains((byte)0);

    /// <summary>
    /// 以區塊為單位決定編碼，這樣前段全是英文、後段才出現中文的 Big5 大檔也能正確處理。
    /// 區塊不是合法 UTF-8 時，用含中文的行投票，避免 UTF-8 檔因少數損壞位元組就被當成 Big5。
    /// </summary>
    public static Encoding DetectBlockEncoding(ReadOnlySpan<byte> block)
    {
        if (Utf8.IsValid(block)) return Encoding.UTF8;

        var utf8Votes = 0;
        foreach (var range in block.Split((byte)'\n'))
        {
            var line = block[range];
            if (Ascii.IsValid(line)) continue;
            utf8Votes += Utf8.IsValid(line) ? 1 : -1;
        }
        return utf8Votes > 0 ? Encoding.UTF8 : Big5;
    }

    private static Encoding CreateBig5()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(Big5CodePage);
    }
}
