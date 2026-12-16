using System.Buffers;
using System.Text;

namespace ParallelFinder.Core;

/// <summary>接收一段解碼後的文字。</summary>
/// <returns>是否繼續讀取。</returns>
internal delegate bool TextBlockHandler(ReadOnlySpan<char> text, long firstLineNumber);

internal readonly record struct TextReadResult(long BytesRead, bool SkippedAsBinary);

/// <summary>
/// 以固定大小區塊串流讀取並解碼，所以數 GB 的 log 也不會耗盡記憶體。
/// 搜尋與預覽共用此類別，確保兩者的編碼判斷與行號完全一致。
/// </summary>
internal static class TextBlockReader
{
    private const int MinBufferSize = 4096;
    private const int BlockSize = 1024 * 1024;

    /// <summary>單行超過此長度時會強制切開，跨越切點的內容可能找不到。</summary>
    private const int MaxLineBytes = 64 * 1024 * 1024;

    public static TextReadResult Read(
        string path, bool skipBinary, TextBlockHandler handler, CancellationToken cancellationToken)
    {
        // 允許其他程式同時寫入或刪除，才能讀取使用中的 log
        using var file = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            BufferSize = 0,
            Options = FileOptions.SequentialScan,
        });

        var initialSize = (int)Math.Clamp(file.Length + 1, MinBufferSize, BlockSize);
        var buffer = ArrayPool<byte>.Shared.Rent(initialSize);
        Stream? transcoded = null;
        try
        {
            Stream source = file;
            long lineNumber = 1;
            long bytesRead = 0;
            var filled = 0;
            var isFirstBlock = true;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var free = buffer.AsSpan(filled);
                var read = source.ReadAtLeast(free, free.Length, throwOnEndOfStream: false);
                var endOfFile = read < free.Length;
                filled += read;
                bytesRead += read;

                var start = 0;
                if (isFirstBlock)
                {
                    isFirstBlock = false;
                    var head = buffer.AsSpan(0, filled);
                    if (TextDecoder.DetectWideEncoding(head) is { } wide)
                    {
                        // 轉成 UTF-8 串流後，後續流程就不必區分編碼
                        file.Position = wide.Preamble.Length;
                        source = transcoded = Encoding.CreateTranscodingStream(file, wide, Encoding.UTF8, leaveOpen: true);
                        filled = 0;
                        bytesRead = 0;
                        continue;
                    }
                    if (skipBinary && TextDecoder.LooksBinary(head))
                        return new TextReadResult(bytesRead, SkippedAsBinary: true);
                    start = TextDecoder.Utf8BomLength(head);
                }

                var end = endOfFile ? filled : buffer.AsSpan(0, filled).LastIndexOf((byte)'\n') + 1;
                if (end == 0 && !endOfFile)
                {
                    if (buffer.Length < MaxLineBytes)
                    {
                        // 行比緩衝區長：放大後繼續讀，BOM 檢查也要重做
                        isFirstBlock = bytesRead == filled && transcoded is null;
                        buffer = Grow(buffer, filled);
                        continue;
                    }
                    end = FindUtf8Boundary(buffer, filled);
                }

                var block = buffer.AsSpan(start, end - start);
                if (!Decode(block, lineNumber, handler) || endOfFile)
                    return new TextReadResult(bytesRead, SkippedAsBinary: false);

                lineNumber += block.Count((byte)'\n');
                buffer.AsSpan(end, filled - end).CopyTo(buffer);
                filled -= end;
            }
        }
        finally
        {
            transcoded?.Dispose();
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static bool Decode(ReadOnlySpan<byte> block, long firstLineNumber, TextBlockHandler handler)
    {
        if (block.IsEmpty) return true;

        var encoding = TextDecoder.DetectBlockEncoding(block);
        var chars = ArrayPool<char>.Shared.Rent(encoding.GetMaxCharCount(block.Length));
        try
        {
            var count = encoding.GetChars(block, chars);
            return handler(chars.AsSpan(0, count), firstLineNumber);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(chars);
        }
    }

    private static byte[] Grow(byte[] buffer, int filled)
    {
        var larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
        buffer.AsSpan(0, filled).CopyTo(larger);
        ArrayPool<byte>.Shared.Return(buffer);
        return larger;
    }

    /// <summary>往前退到 UTF-8 字元的起點，避免把一個字切成兩半。</summary>
    private static int FindUtf8Boundary(byte[] buffer, int filled)
    {
        const int maxContinuationBytes = 3;
        for (var i = filled - 1; i > 0 && i >= filled - 1 - maxContinuationBytes; i--)
        {
            if ((buffer[i] & 0xC0) == 0xC0) return i;
            if ((buffer[i] & 0x80) == 0) break;
        }
        return filled;
    }
}
