using HexCompare;
using HexCompare.Core;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal static class Tests
{
    private static int assertions;
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "hexcompare-tests-" + Guid.NewGuid().ToString("N"));
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code,
        IntPtr input, int inputSize, IntPtr output, int outputSize, out int bytes, IntPtr overlapped);
    [STAThread]
    public static void Main(string[] args)
    {
        Directory.CreateDirectory(Folder);
        try
        {
            Check([], []); Check([1, 2, 3], [1, 2, 3]); Check([], [0, 0, 7]); Check([0, 0], []);
            Check([1, 2, 3, 4, 5], [1, 9, 9, 4, 5, 0]);
            Check(Enumerable.Repeat((byte)1, 1000).ToArray(), new byte[1000]);
            var boundaryA = new byte[1024 * 1024 + 17]; var boundaryB = (byte[])boundaryA.Clone();
            boundaryB[1024 * 1024 - 1] = 1; boundaryB[1024 * 1024] = 1; boundaryB[^1] = 2;
            Check(boundaryA, boundaryB);
            var random = new Random(4291);
            for (int trial = 0; trial < 80; trial++)
            {
                var a = new byte[random.Next(0, 5000)]; random.NextBytes(a);
                var b = trial % 2 == 0 ? (byte[])a.Clone() : new byte[random.Next(0, 5000)];
                if (trial % 2 != 0) random.NextBytes(b);
                for (int i = 0; i < b.Length; i += random.Next(1, 100)) b[i] ^= 255;
                Check(a, b);
            }
            string first = Path.Combine(Folder, "a.bin"), second = Path.Combine(Folder, "b.bin");
            File.WriteAllBytes(first, new byte[100]); File.WriteAllBytes(second, new byte[100]);
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel(); bool canceled = false;
                try { using var result = ComparisonEngine.Compare(first, second, cancellation: cts.Token); } catch (OperationCanceledException) { canceled = true; }
                Assert(canceled, "Cancellation");
            }
            using (var same = ComparisonEngine.Compare(first, first)) Assert(same.Different == 0, "Same file");
            AssertReleased(first); AssertReleased(second);
            CheckReleasedResult(first, second);
            using (var exportResult = ComparisonEngine.Compare(first, second))
            {
                string csv = Path.Combine(Folder, "canceled.csv");
                using var cts = new CancellationTokenSource(); cts.Cancel(); bool canceled = false;
                try { exportResult.ExportCsv(csv, cts.Token); } catch (OperationCanceledException) { canceled = true; }
                Assert(canceled && !File.Exists(csv) && Directory.GetFiles(Folder, "*.partial").Length == 0, "Canceled export is atomic");
                File.WriteAllText(csv, "preserved"); bool protectedOutput = false;
                try { exportResult.ExportCsv(csv, default); } catch (IOException) { protectedOutput = true; }
                Assert(protectedOutput && File.ReadAllText(csv) == "preserved", "Export preserves existing files"); File.Delete(csv);
            }
            File.WriteAllBytes(first, new byte[3 * 1024 * 1024]); File.WriteAllBytes(second, new byte[3 * 1024 * 1024]);
            using (var cts = new CancellationTokenSource())
            {
                bool canceled = false;
                var before = Directory.GetFiles(Path.GetTempPath(), "hexcompare-*.map").Order().ToArray();
                try { using var result = ComparisonEngine.Compare(first, second, new CancelProgress(cts), cts.Token); } catch (OperationCanceledException) { canceled = true; }
                Assert(canceled, "Mid-comparison cancellation");
                Assert(before.SequenceEqual(Directory.GetFiles(Path.GetTempPath(), "hexcompare-*.map").Order()), "Canceled comparison removes map");
                AssertReleased(first); AssertReleased(second);
            }
            bool failed = false;
            try { using var result = ComparisonEngine.Compare(first, Path.Combine(Folder, "missing.bin")); }
            catch (FileNotFoundException) { failed = true; }
            Assert(failed, "Failure opening second input"); AssertReleased(first);
            string oversized = Path.Combine(Folder, "oversized.bin"); Sparse(oversized, ComparisonEngine.MaxFileSize + 1);
            bool rejected = false;
            try { using var result = ComparisonEngine.Compare(oversized, first); } catch (InvalidDataException) { rejected = true; }
            Assert(rejected, "5 GB limit"); File.Delete(oversized);
            if (args.Contains("--large"))
            {
                Console.WriteLine("Comparando dois arquivos esparsos de exatamente 5 GB...");
                Sparse(first, ComparisonEngine.MaxFileSize); Sparse(second, ComparisonEngine.MaxFileSize);
                using (var stream = new FileStream(second, FileMode.Open, FileAccess.Write)) { stream.Position = ComparisonEngine.MaxFileSize - 1; stream.WriteByte(0xFF); }
                var memoryBefore = Environment.WorkingSet;
                using var result = ComparisonEngine.Compare(first, second);
                Assert(result.Different == 1 && result.RangeCount == 1, "5 GB difference count");
                Assert(result.Ranges().Single() == new Difference(ComparisonEngine.MaxFileSize - 1, 1), "64-bit offset");
                Assert(result.HashA != result.HashB, "5 GB hashes differ");
                AssertReleased(first); AssertReleased(second);
                Console.WriteLine($"5 GB: {result.Elapsed.TotalSeconds:F2}s; working set {Environment.WorkingSet / 1024 / 1024} MiB (before {memoryBefore / 1024 / 1024} MiB)");
            }
            if (args.Contains("--ui")) UiSmoke(first, second);
            Console.WriteLine($"PASS: {assertions} verificações.");
        }
        finally { Directory.Delete(Folder, true); }
    }
    private static void Sparse(string path, long length)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite);
        if (!DeviceIoControl(stream.SafeFileHandle, 0x900C4, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero))
            throw new IOException("Could not create sparse test file.");
        stream.SetLength(length);
    }
    private static void Check(byte[] a, byte[] b)
    {
        string first = Path.Combine(Folder, "a.bin"), second = Path.Combine(Folder, "b.bin");
        File.WriteAllBytes(first, a); File.WriteAllBytes(second, b);
        var expected = new List<Difference>(); long different = 0; long start = -1;
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            bool diff = i >= a.Length || i >= b.Length || a[i] != b[i];
            if (diff) { different++; if (start < 0) start = i; }
            else if (start >= 0) { expected.Add(new(start, i - start)); start = -1; }
        }
        if (start >= 0) expected.Add(new(start, Math.Max(a.Length, b.Length) - start));
        using var result = ComparisonEngine.Compare(first, second);
        Assert(result.Different == different, "Different bytes");
        Assert(result.RangeCount == expected.Count, "Range count");
        Assert(result.Ranges().SequenceEqual(expected), "Exact ranges");
        Assert(result.HashA == Convert.ToHexString(SHA256.HashData(a)), "SHA-256 A");
        Assert(result.HashB == Convert.ToHexString(SHA256.HashData(b)), "SHA-256 B");
        long offset = 0; var pages = new List<Difference>();
        do { var page = result.Page(offset, 3); pages.AddRange(page.Items); offset = page.NextOffset; if (!page.HasMore) break; } while (true);
        Assert(pages.SequenceEqual(expected), "Pagination no omissions/duplicates");
        foreach (var range in expected)
        {
            Assert(result.ReadBytes(true, range.Offset, 16).SequenceEqual(a.Skip((int)range.Offset).Take(16)), "Preview A");
            Assert(result.ReadBytes(false, range.Offset, 16).SequenceEqual(b.Skip((int)range.Offset).Take(16)), "Preview B");
        }
        string csv = Path.Combine(Folder, "report.csv"); result.ExportCsv(csv, default);
        string report = File.ReadAllText(csv); Assert(report.Contains(result.HashA) && report.Contains(result.HashB), "Export hashes"); File.Delete(csv);
        AssertReleased(first); AssertReleased(second);
    }
    private static void AssertReleased(string path)
    {
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert(exclusive.CanWrite, "Original released for exclusive access");
    }
    private static void CheckReleasedResult(string first, string second)
    {
        File.WriteAllBytes(first, [1, 2, 3]); File.WriteAllBytes(second, [1, 9, 3]);
        using var result = ComparisonEngine.Compare(first, second);
        var range = result.Ranges().Single(); string originalHash = result.HashA;
        AssertReleased(first); AssertReleased(second);
        Assert(result.Preview(true, range) == "02", "Preview after closing originals");
        AssertReleased(first);
        File.WriteAllBytes(first, [1, 8, 3]);
        File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddMinutes(1));
        Assert(result.Preview(true, range).StartsWith("Indisponível"), "Changed bytes are not presented as original");
        bool changed = false;
        try { result.ReadBytes(true, 1, 1); } catch (IOException) { changed = true; }
        Assert(changed, "Explorer rejects modified input"); AssertReleased(first);
        string renamed = second + ".renamed"; File.Move(second, renamed); File.Delete(renamed);
        Assert(result.Preview(false, range).StartsWith("Indisponível"), "Removed input handled");
        File.Delete(first);
        Assert(result.Page(0).Items.Single() == range && result.Different == 1 && result.HashA == originalHash,
            "Original summary survives input removal");
        string csv = Path.Combine(Folder, "removed-inputs.csv"); result.ExportCsv(csv, default);
        string report = File.ReadAllText(csv);
        Assert(report.Contains(originalHash) && report.Contains("Indisponível"), "Export preserves summary with unavailable bytes");
        File.Delete(csv);
        File.WriteAllBytes(first, new byte[100]); File.WriteAllBytes(second, new byte[100]);
    }
    private static void UiSmoke(string first, string second)
    {
        var a = new byte[4096]; new Random(7).NextBytes(a); var b = (byte[])a.Clone();
        b[0] = 0; b[31] ^= 1; b[32] ^= 1; b[500] ^= 255; b[501] ^= 255; b[4095] ^= 1;
        File.WriteAllBytes(first, a); File.WriteAllBytes(second, b);
        ApplicationConfiguration.Initialize();
        // como no Application.Run: as continuações dos await voltam para esta thread (senão a seção "Diferenças",
        // que só ganha janela ao aparecer, criaria os controles numa thread do pool, sem fila de mensagens)
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        using var form = new MainForm(); form.Show(); Application.DoEvents();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (var pair in new[] { ("fileA", first), ("fileB", second) })
        {
            object card = typeof(MainForm).GetField(pair.Item1, flags)!.GetValue(form)!;
            card.GetType().GetMethod("SetFile", flags)!.Invoke(card, [pair.Item2]);
        }
        var task = (Task)typeof(MainForm).GetMethod("CompareAsync", flags)!.Invoke(form, null)!;
        var limit = DateTime.UtcNow.AddSeconds(20);
        while (!task.IsCompleted && DateTime.UtcNow < limit)
        {
            var antes = DateTime.UtcNow;
            Application.DoEvents(); Thread.Sleep(10);
            if (DateTime.UtcNow - antes > TimeSpan.FromSeconds(1)) Console.WriteLine($"Aviso: a janela ficou {(DateTime.UtcNow - antes).TotalSeconds:0.0} s sem responder.");
        }
        Assert(task.IsCompletedSuccessfully, "UI comparison completes");
        var status = (Label)typeof(MainForm).GetField("status", flags)!.GetValue(form)!;
        Assert(status.Text == "Arquivos diferentes", "UI result");
        var total = (Label)typeof(MainForm).GetField("totalDifferences", flags)!.GetValue(form)!;
        Console.WriteLine($"diag: thread={Environment.CurrentManagedThreadId} ctx={SynchronizationContext.Current?.GetType().Name} handle={total.IsHandleCreated} invoke={total.InvokeRequired}");
        Assert(total.Text == "Total de diferenças: 6", "UI counts individual differing bytes (tela: " + total.Text + ")");
        var grid = (DataGridView)typeof(MainForm).GetField("grid", flags)!.GetValue(form)!;
        Assert(grid.Rows.Count == 4, "UI groups 6 differences into 4 intervals");
        AssertReleased(first); AssertReleased(second);
        Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "screenshots"));
        using var bitmap = new Bitmap(form.Width, form.Height); form.DrawToBitmap(bitmap, form.ClientRectangle with { Width = form.Width, Height = form.Height });
        string shot = Path.Combine(AppContext.BaseDirectory, "screenshots", "comparison.png"); bitmap.Save(shot);
        Console.WriteLine("Screenshot: " + shot);
        form.Close();
    }
    private static void Assert(bool condition, string description) { assertions++; if (!condition) throw new Exception("FAIL: " + description); }
    private sealed class CancelProgress(CancellationTokenSource source) : IProgress<ComparisonProgress>
    {
        public void Report(ComparisonProgress value) => source.Cancel();
    }
}
