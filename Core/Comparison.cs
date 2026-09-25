using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace HexCompare.Core;

public record ComparisonProgress(long Processed, long Total, long Different, TimeSpan Elapsed);
public record Difference(long Offset, long Length);
public record DifferencePage(List<Difference> Items, long NextOffset, bool HasMore);

public sealed class ComparisonResult : IDisposable
{
    public string PathA { get; }
    public string PathB { get; }
    public long SizeA { get; }
    public long SizeB { get; }
    public long Total => Math.Max(SizeA, SizeB);
    public long Different { get; }
    public long RangeCount { get; }
    public string HashA { get; }
    public string HashB { get; }
    public TimeSpan Elapsed { get; }
    private readonly DateTime lastWriteA, lastWriteB;
    private readonly string bitmapPath;

    internal ComparisonResult(string pathA, string pathB, long sizeA, long sizeB,
        DateTime lastWriteA, DateTime lastWriteB, string bitmapPath,
        long different, long ranges, string hashA, string hashB, TimeSpan elapsed)
    {
        PathA = Path.GetFullPath(pathA); PathB = Path.GetFullPath(pathB); this.bitmapPath = bitmapPath;
        SizeA = sizeA; SizeB = sizeB; this.lastWriteA = lastWriteA; this.lastWriteB = lastWriteB;
        Different = different; RangeCount = ranges; HashA = hashA; HashB = hashB; Elapsed = elapsed;
    }

    // The bitmap uses one bit per compared position: at most 625 MB for a 5 GB input.
    // Enumerating ranges is streaming, even when every other byte differs.
    public IEnumerable<Difference> Ranges(long start = 0, CancellationToken cancellation = default)
    {
        using var map = new FileStream(bitmapPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
        map.Position = start / 8;
        long position = start - start % 8, runStart = -1;
        var buffer = new byte[65536];
        int count;
        while ((count = map.Read(buffer)) > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            for (int i = 0; i < count && position < Total; i++)
            {
                byte mask = buffer[i];
                if (position >= start && position + 8 <= Total)
                {
                    if (mask == 0 && runStart < 0) { position += 8; continue; }
                    if (mask == 255 && runStart >= 0) { position += 8; continue; }
                }
                for (int bit = 0; bit < 8 && position < Total; bit++, position++)
                {
                    if (position < start) continue;
                    bool different = (mask & (1 << bit)) != 0;
                    if (different && runStart < 0) runStart = position;
                    else if (!different && runStart >= 0)
                    {
                        yield return new Difference(runStart, position - runStart);
                        runStart = -1;
                    }
                }
            }
        }
        if (runStart >= 0) yield return new Difference(runStart, Total - runStart);
    }

    public DifferencePage Page(long start, int pageSize = 100, CancellationToken cancellation = default)
    {
        var items = new List<Difference>(pageSize);
        using var enumerator = Ranges(start, cancellation).GetEnumerator();
        while (enumerator.MoveNext())
        {
            var difference = enumerator.Current;
            items.Add(difference);
            if (items.Count == pageSize)
                return new(items, difference.Offset + difference.Length, enumerator.MoveNext());
        }
        return new(items, Total, false);
    }

    public byte[] ReadBytes(bool first, long offset, int count)
    {
        count = (int)Math.Min(count, Math.Max(0, (first ? SizeA : SizeB) - offset));
        var bytes = new byte[count];
        if (count == 0) return bytes;
        // The result owns no original handles. Each preview closes its short-lived reader.
        using var file = new FileStream(first ? PathA : PathB, FileMode.Open, FileAccess.Read,
            FileShare.Read, 4096, FileOptions.RandomAccess);
        if (file.Length != (first ? SizeA : SizeB) ||
            File.GetLastWriteTimeUtc(file.SafeFileHandle) != (first ? lastWriteA : lastWriteB))
            throw new IOException("O arquivo foi alterado após a comparação. Compare novamente para consultar seus bytes.");
        int read = 0;
        while (read < count)
        {
            int n = RandomAccess.Read(file.SafeFileHandle, bytes.AsSpan(read), offset + read);
            if (n == 0) throw new EndOfStreamException("O arquivo terminou antes do esperado.");
            read += n;
        }
        return bytes;
    }

    public string Preview(bool first, Difference difference)
    {
        try
        {
            var bytes = ReadBytes(first, difference.Offset, (int)Math.Min(16, difference.Length));
            return bytes.Length == 0 ? "— ausente —" : Convert.ToHexString(bytes).Chunk(2)
                .Select(chars => new string(chars)).Aggregate((x, y) => x + " " + y);
        }
        catch (IOException) { return "Indisponível: arquivo alterado ou inacessível"; }
        catch (UnauthorizedAccessException) { return "Indisponível: acesso negado"; }
    }

    public void ExportCsv(string path, CancellationToken cancellation)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            WriteCsv(temporary, cancellation);
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: false);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private void WriteCsv(string path, CancellationToken cancellation)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(file, new UTF8Encoding(true));
        static string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        writer.WriteLine("Campo;Valor");
        writer.WriteLine($"Arquivo A;{Q(PathA)}"); writer.WriteLine($"Arquivo B;{Q(PathB)}");
        writer.WriteLine($"Tamanho A;{SizeA}"); writer.WriteLine($"Tamanho B;{SizeB}");
        writer.WriteLine($"SHA-256 A;{HashA}"); writer.WriteLine($"SHA-256 B;{HashB}");
        writer.WriteLine($"Bytes diferentes;{Different}"); writer.WriteLine($"Intervalos;{RangeCount}");
        writer.WriteLine();
        writer.WriteLine("Offset inicial (hex);Offset final (hex);Offset inicial (decimal);Quantidade de bytes;A (previa de ate 16 bytes);B (previa de ate 16 bytes)");
        foreach (var range in Ranges(0, cancellation))
        {
            cancellation.ThrowIfCancellationRequested();
            writer.WriteLine($"0x{range.Offset:X};0x{range.Offset + range.Length - 1:X};{range.Offset.ToString(CultureInfo.InvariantCulture)};{range.Length};{Preview(true, range)};{Preview(false, range)}");
        }
    }

    public void Dispose()
    {
        try { File.Delete(bitmapPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

public static class ComparisonEngine
{
    public const long MaxFileSize = 5_000_000_000L;
    private const int BlockSize = 1024 * 1024;

    public static ComparisonResult Compare(string pathA, string pathB, IProgress<ComparisonProgress>? progress = null,
        CancellationToken cancellation = default)
    {
        FileStream? a = null, b = null;
        string bitmapPath = Path.Combine(Path.GetTempPath(), $"hexcompare-{Guid.NewGuid():N}.map");
        try
        {
            a = Open(pathA); b = Open(pathB);
            if (a.Length > MaxFileSize || b.Length > MaxFileSize)
                throw new InvalidDataException("Cada arquivo deve ter no máximo 5 GB (5.000.000.000 bytes).");
            long sizeA = a.Length, sizeB = b.Length;
            DateTime lastWriteA = File.GetLastWriteTimeUtc(a.SafeFileHandle), lastWriteB = File.GetLastWriteTimeUtc(b.SafeFileHandle);
            using var shaA = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var shaB = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var map = new FileStream(bitmapPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536);
            var bytesA = new byte[BlockSize]; var bytesB = new byte[BlockSize]; var mask = new byte[BlockSize / 8];
            long total = Math.Max(a.Length, b.Length), processed = 0, different = 0, ranges = 0;
            bool previousDifferent = false;
            var timer = Stopwatch.StartNew(); long lastReport = -100;
            while (processed < total)
            {
                cancellation.ThrowIfCancellationRequested();
                int countA = a.ReadAtLeast(bytesA, BlockSize, throwOnEndOfStream: false);
                int countB = b.ReadAtLeast(bytesB, BlockSize, throwOnEndOfStream: false);
                shaA.AppendData(bytesA, 0, countA); shaB.AppendData(bytesB, 0, countB);
                int count = Math.Max(countA, countB);
                Array.Clear(mask);
                if (countA == countB && bytesA.AsSpan(0, countA).SequenceEqual(bytesB.AsSpan(0, countB)))
                    previousDifferent = false;
                else
                {
                    for (int i = 0; i < count; i++)
                    {
                        bool diff = i >= countA || i >= countB || bytesA[i] != bytesB[i];
                        if (diff)
                        {
                            mask[i >> 3] |= (byte)(1 << (i & 7)); different++;
                            if (!previousDifferent) ranges++;
                        }
                        previousDifferent = diff;
                    }
                }
                map.Write(mask, 0, (count + 7) / 8);
                processed += count;
                if (timer.ElapsedMilliseconds - lastReport >= 100)
                {
                    progress?.Report(new(processed, total, different, timer.Elapsed));
                    lastReport = timer.ElapsedMilliseconds;
                }
            }
            cancellation.ThrowIfCancellationRequested();
            progress?.Report(new(total, total, different, timer.Elapsed));
            return new(pathA, pathB, sizeA, sizeB, lastWriteA, lastWriteB, bitmapPath, different, ranges,
                Convert.ToHexString(shaA.GetHashAndReset()), Convert.ToHexString(shaB.GetHashAndReset()), timer.Elapsed);
        }
        catch
        {
            try { File.Delete(bitmapPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        finally
        {
            // Release both originals on success, cancellation and failure, before returning.
            a?.Dispose(); b?.Dispose();
        }
    }

    private static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read, BlockSize, FileOptions.SequentialScan);
}
