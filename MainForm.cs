using HexCompare.Core;

namespace HexCompare;

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(14, 16, 15);
    public static readonly Color Card = Color.FromArgb(24, 27, 25);
    public static readonly Color Border = Color.FromArgb(49, 55, 51);
    public static readonly Color Green = Color.FromArgb(30, 215, 96);
    public static readonly Color Text = Color.FromArgb(241, 245, 242);
    public static readonly Color Muted = Color.FromArgb(151, 162, 155);
    public static readonly Color Orange = Color.FromArgb(255, 184, 107);
    public static Label Label(string text, float size = 10, Color? color = null, bool bold = false) => new()
    {
        Text = text, ForeColor = color ?? Text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
        AutoSize = true, Margin = new Padding(0, 0, 0, 6), BackColor = Color.Transparent
    };
    public static Button Button(string text, bool primary = false)
    {
        var button = new DarkButton { Text = text, AutoSize = true, Height = 38, MinimumSize = new Size(100, 36),
            Padding = new Padding(14, 4, 14, 4), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            BackColor = primary ? Green : Card, ForeColor = primary ? Background : Text,
            Font = new Font("Segoe UI", 10, FontStyle.Bold), Margin = new Padding(0, 0, 10, 0) };
        button.FlatAppearance.BorderColor = primary ? Green : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(60, 235, 123) : Border;
        return button;
    }
    public static DataGridView Grid() => new()
    {
        Dock = DockStyle.Fill, BackgroundColor = Card, BorderStyle = BorderStyle.None,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, ReadOnly = true,
        AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        EnableHeadersVisualStyles = false, ColumnHeadersHeight = 38, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        GridColor = Border, RowTemplate = { Height = 33 },
        DefaultCellStyle = new DataGridViewCellStyle { BackColor = Card, ForeColor = Text, SelectionBackColor = Color.FromArgb(30, 70, 43),
            SelectionForeColor = Text, Font = new Font("Consolas", 10), Padding = new Padding(8, 0, 0, 0) },
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(32, 37, 33), ForeColor = Muted,
            Font = new Font("Segoe UI", 9, FontStyle.Bold), Padding = new Padding(8, 0, 0, 0) }
    };
}

internal sealed class DarkButton : Button
{
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Enabled) { base.OnPaint(e); return; }
        e.Graphics.Clear(Theme.Card);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(100, 112, 104),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class FileCard : Panel
{
    public string? FilePath { get; private set; }
    public event Action? Changed;
    private readonly Label filename = Theme.Label("Selecione um arquivo", 14, bold: true);
    private readonly Label detail = Theme.Label("Qualquer extensão · até 5 GB", 9, Theme.Muted);
    private readonly Label pathLabel = Theme.Label("ou arraste um arquivo para cá", 9, Theme.Muted);
    private readonly Button choose = Theme.Button("Escolher arquivo");
    private readonly ToolTip tooltip = new();

    public FileCard(string title)
    {
        Dock = DockStyle.Fill; BackColor = Theme.Card; Padding = new Padding(20); AllowDrop = true;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1 };
        layout.Controls.Add(Theme.Label(title, 9, Theme.Green, true));
        filename.AutoSize = false; filename.Dock = DockStyle.Fill; filename.AutoEllipsis = true;
        pathLabel.AutoSize = false; pathLabel.Dock = DockStyle.Fill; pathLabel.AutoEllipsis = true;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(filename); layout.Controls.Add(detail); layout.Controls.Add(pathLabel); layout.Controls.Add(choose);
        Controls.Add(layout);
        choose.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Title = title, Filter = "Todos os arquivos (*.*)|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) == DialogResult.OK) SetFile(dialog.FileName);
        };
        DragEnter += (_, e) => { if (Enabled && e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy; };
        DragDrop += (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1) SetFile(files[0]); };
    }

    private void SetFile(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists) throw new IOException("Selecione um arquivo válido.");
            if (file.Length > ComparisonEngine.MaxFileSize) throw new IOException("O limite por arquivo é 5 GB (5.000.000.000 bytes).");
            FilePath = file.FullName; filename.Text = file.Name;
            detail.Text = $"{MainForm.SizeText(file.Length)}  ·  {file.Length:N0} bytes";
            pathLabel.Text = file.FullName; tooltip.SetToolTip(pathLabel, file.FullName); tooltip.SetToolTip(filename, file.Name);
            Changed?.Invoke();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Não foi possível selecionar", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    protected override void Dispose(bool disposing) { if (disposing) tooltip.Dispose(); base.Dispose(disposing); }
}

public sealed class MainForm : Form
{
    private readonly FileCard fileA = new("01  /  ARQUIVO A"), fileB = new("02  /  ARQUIVO B");
    private readonly Button compare = Theme.Button("Comparar arquivos", true), cancel = Theme.Button("Cancelar");
    private readonly Button export = Theme.Button("Exportar CSV"), previous = Theme.Button("← Anterior"), next = Theme.Button("Próxima →");
    private readonly Label status = Theme.Label("Pronto para comparar", 12, bold: true);
    private readonly Label progressText = Theme.Label("Selecione os dois arquivos para começar.", 9, Theme.Muted);
    private readonly Label totalDifferences = Theme.Label("Total de diferenças: —", 16, Theme.Muted, true);
    private readonly Label countLabel = Theme.Label("Nenhuma comparação realizada", 10, Theme.Muted);
    private readonly Label pageLabel = Theme.Label("Página 1", 9, Theme.Muted);
    private readonly Label empty = Theme.Label("As diferenças aparecerão aqui após a comparação.", 12, Theme.Muted);
    private readonly ProgressBar progressBar = new() { Dock = DockStyle.Fill, Maximum = 1000, Height = 6, Style = ProgressBarStyle.Continuous };
    private readonly TextBox hashA = HashBox(), hashB = HashBox();
    private readonly DataGridView grid = Theme.Grid();
    private ComparisonResult? result;
    private CancellationTokenSource? cancellation;
    private bool busy, closeRequested;
    private long nextOffset;
    private readonly List<long> pageStarts = [0];
    private int pageIndex;
    private int displayedPageIndex;

    public MainForm()
    {
        Text = "HEX / COMPARE — Comparador de arquivos"; BackColor = Theme.Background; ForeColor = Theme.Text;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Segoe UI", 10); StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1180, 880); MinimumSize = new Size(980, 800); AutoScaleMode = AutoScaleMode.Dpi;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 22, 28, 16), ColumnCount = 1, RowCount = 8 };
        foreach (int height in new[] { 85, 210, 52, 78, 130, 64 }) root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        Controls.Add(root);
        var heading = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        heading.Controls.Add(Theme.Label("HEX / COMPARE", 25, bold: true));
        heading.Controls.Add(Theme.Label("Precisão byte a byte.  Qualquer extensão.  Tudo no seu computador.", 10, Theme.Muted)); root.Controls.Add(heading);
        var files = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, 15) };
        files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fileA.Margin = new Padding(0, 0, 8, 0); fileB.Margin = new Padding(8, 0, 0, 0);
        files.Controls.Add(fileA); files.Controls.Add(fileB); root.Controls.Add(files);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        actions.Controls.Add(compare); actions.Controls.Add(cancel);
        var local = Theme.Label("LOCAL  /  SHA-256  /  LIMITE DE 5 GB POR ARQUIVO", 9, Theme.Muted);
        local.Margin = new Padding(12, 11, 0, 0); actions.Controls.Add(local); root.Controls.Add(actions);
        var progress = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 0, 0, 14) };
        progress.RowStyles.Add(new RowStyle(SizeType.Absolute, 27)); progress.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        progress.RowStyles.Add(new RowStyle(SizeType.Absolute, 6));
        progress.Controls.Add(status); progress.Controls.Add(progressText); progress.Controls.Add(progressBar); root.Controls.Add(progress);
        var hashes = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(14, 10, 14, 8), ColumnCount = 3, RowCount = 3, Margin = new Padding(0, 0, 0, 12) };
        hashes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34)); hashes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); hashes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        hashes.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); hashes.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); hashes.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        var hashTitle = Theme.Label("IMPRESSÕES DIGITAIS  /  SHA-256", 9, Theme.Green, true);
        hashes.Controls.Add(hashTitle, 0, 0); hashes.SetColumnSpan(hashTitle, 3);
        AddHash(hashes, "A", hashA, 1); AddHash(hashes, "B", hashB, 2); root.Controls.Add(hashes);
        var listHeading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        listHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); listHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
        var listTitles = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        listTitles.Controls.Add(totalDifferences); listTitles.Controls.Add(countLabel);
        listHeading.Controls.Add(listTitles); export.Anchor = AnchorStyles.Right | AnchorStyles.Top; listHeading.Controls.Add(export); root.Controls.Add(listHeading);
        grid.Columns.Add("offset", "OFFSET INICIAL"); grid.Columns.Add("length", "BYTES");
        grid.Columns.Add("a", "ARQUIVO A · HEX"); grid.Columns.Add("b", "ARQUIVO B · HEX");
        grid.Columns[0].FillWeight = 18; grid.Columns[1].FillWeight = 12; grid.Columns[2].FillWeight = 35; grid.Columns[3].FillWeight = 35;
        foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        var gridPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = Padding.Empty };
        gridPanel.Controls.Add(grid); empty.Dock = DockStyle.Fill; empty.AutoSize = false; empty.TextAlign = ContentAlignment.MiddleCenter;
        gridPanel.Controls.Add(empty); empty.BringToFront(); root.Controls.Add(gridPanel);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        footer.Controls.Add(next); footer.Controls.Add(previous); pageLabel.Margin = new Padding(0, 10, 18, 0); footer.Controls.Add(pageLabel);
        var hint = Theme.Label("Prévia: 16 bytes por intervalo · Duplo clique para explorar", 9, Theme.Muted);
        hint.Margin = new Padding(0, 10, 24, 0); footer.Controls.Add(hint); root.Controls.Add(footer);
        compare.Click += async (_, _) => await CompareAsync(); cancel.Click += (_, _) => cancellation?.Cancel();
        export.Click += async (_, _) => await ExportAsync();
        next.Click += async (_, _) => { pageIndex++; if (pageStarts.Count <= pageIndex) pageStarts.Add(nextOffset); await LoadPageAsync(); };
        previous.Click += async (_, _) => { pageIndex--; await LoadPageAsync(); };
        fileA.Changed += Reset; fileB.Changed += Reset;
        grid.CellDoubleClick += (_, e) => { if (!busy && result != null && e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is Difference range) new DetailForm(result, range).ShowDialog(this); };
        FormClosing += (_, e) =>
        {
            if (busy) { closeRequested = true; cancellation?.Cancel(); e.Cancel = true; }
            else result?.Dispose();
        };
        UpdateButtons();
    }

    private static TextBox HashBox() => new() { ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Card,
        ForeColor = Theme.Muted, Font = new Font("Consolas", 10), Dock = DockStyle.Fill, Text = "Aguardando comparação…", Margin = new Padding(0, 6, 8, 0) };
    private void AddHash(TableLayoutPanel layout, string title, TextBox hash, int row)
    {
        layout.Controls.Add(Theme.Label(title, 11, Theme.Muted, true), 0, row); layout.Controls.Add(hash, 1, row);
        var copy = Theme.Button("Copiar"); copy.MinimumSize = new Size(80, 26); copy.Height = 26; copy.Font = new Font("Segoe UI", 8); copy.Padding = Padding.Empty;
        copy.Click += (_, _) => { if (hash.Text.Length == 64) { try { Clipboard.SetText(hash.Text); } catch (Exception ex) { ShowError(ex); } } };
        layout.Controls.Add(copy, 2, row);
    }
    public static string SizeText(long bytes) => bytes >= 1_000_000_000 ? $"{bytes / 1_000_000_000d:0.00} GB" : bytes >= 1_000_000 ? $"{bytes / 1_000_000d:0.00} MB" : bytes >= 1_000 ? $"{bytes / 1_000d:0.0} KB" : $"{bytes} B";
    private void UpdateButtons()
    {
        compare.Enabled = !busy && fileA.FilePath != null && fileB.FilePath != null;
        cancel.Enabled = busy && cancellation != null; export.Enabled = !busy && result != null;
        fileA.Enabled = fileB.Enabled = !busy; previous.Enabled = !busy && pageIndex > 0;
        next.Enabled = !busy && result != null && nextOffset < result.Total && grid.Rows.Count > 0;
    }
    private void Reset()
    {
        result?.Dispose(); result = null; grid.Rows.Clear(); empty.Visible = true;
        empty.Text = "As diferenças aparecerão aqui após a comparação.";
        status.Text = "Pronto para comparar"; status.ForeColor = Theme.Text;
        progressText.Text = "Selecione os dois arquivos e clique em Comparar arquivos.";
        countLabel.Text = "Nenhuma comparação realizada"; hashA.Text = hashB.Text = "Aguardando comparação…";
        totalDifferences.Text = "Total de diferenças: —"; totalDifferences.ForeColor = Theme.Muted;
        progressBar.Value = 0; pageStarts.Clear(); pageStarts.Add(0); pageIndex = displayedPageIndex = 0; nextOffset = 0; pageLabel.Text = "Página 1"; UpdateButtons();
    }
    private async Task CompareAsync()
    {
        Reset(); busy = true; cancellation = new CancellationTokenSource(); UpdateButtons();
        status.Text = "Comparando e calculando SHA-256…"; status.ForeColor = Theme.Green;
        empty.Text = "Lendo os arquivos em blocos. Aguarde…";
        var reporter = new Progress<ComparisonProgress>(p =>
        {
            progressBar.Value = p.Total == 0 ? 1000 : (int)(p.Processed * 1000 / p.Total);
            totalDifferences.Text = $"Total de diferenças: {p.Different:N0}";
            totalDifferences.ForeColor = p.Different == 0 ? Theme.Green : Theme.Orange;
            countLabel.Text = "Contagem em andamento · Cada byte diferente conta como 1 diferença";
            double speed = p.Elapsed.TotalSeconds > 0 ? p.Processed / p.Elapsed.TotalSeconds : 0;
            progressText.Text = $"{SizeText(p.Processed)} / {SizeText(p.Total)}  ·  {SizeText((long)speed)}/s  ·  {p.Different:N0} bytes diferentes  ·  {p.Elapsed:hh\\:mm\\:ss}";
        });
        try
        {
            result = await Task.Run(() => ComparisonEngine.Compare(fileA.FilePath!, fileB.FilePath!, reporter, cancellation.Token));
            status.Text = result.Different == 0 ? "Arquivos idênticos" : "Arquivos diferentes";
            status.ForeColor = result.Different == 0 ? Theme.Green : Theme.Orange;
            hashA.Text = result.HashA; hashB.Text = result.HashB; progressBar.Value = 1000;
            totalDifferences.Text = $"Total de diferenças: {result.Different:N0}";
            totalDifferences.ForeColor = result.Different == 0 ? Theme.Green : Theme.Orange;
            countLabel.Text = $"{result.Different:N0} bytes diferentes em {result.RangeCount:N0} intervalos · 1 diferença = 1 byte";
            progressText.Text = $"{SizeText(result.Total)} comparados  ·  {result.Elapsed.TotalSeconds:0.00} s  ·  SHA-256 calculado para os dois arquivos";
            await PopulatePageAsync();
        }
        catch (OperationCanceledException) { Reset(); status.Text = "Comparação cancelada"; empty.Text = "A comparação foi cancelada. Você pode iniciar novamente."; progressText.Text = "Nenhum resultado parcial foi mantido."; }
        catch (Exception ex) { Reset(); status.Text = "Não foi possível concluir"; empty.Text = "Verifique os arquivos e tente novamente."; progressText.Text = "Comparação não concluída."; ShowError(ex); }
        finally { busy = false; cancellation.Dispose(); cancellation = null; UpdateButtons(); if (closeRequested) Close(); }
    }
    private async Task PopulatePageAsync()
    {
        if (result == null) return;
        var page = await Task.Run(() => result.Page(pageStarts[pageIndex], cancellation: cancellation?.Token ?? default));
        grid.Rows.Clear();
        foreach (var range in page.Items)
        {
            int index = grid.Rows.Add($"0x{range.Offset:X10}", range.Length.ToString("N0"), result.Preview(true, range), result.Preview(false, range));
            grid.Rows[index].Tag = range;
        }
        nextOffset = page.HasMore ? page.NextOffset : result.Total;
        empty.Visible = page.Items.Count == 0; empty.Text = result.Different == 0 ? "Tudo certo. Nenhuma diferença encontrada." : "Fim da lista de diferenças.";
        pageLabel.Text = $"Página {pageIndex + 1:N0}";
        displayedPageIndex = pageIndex;
    }
    private async Task LoadPageAsync()
    {
        busy = true; cancellation = new CancellationTokenSource(); UpdateButtons();
        try { await PopulatePageAsync(); }
        catch (OperationCanceledException) { pageIndex = displayedPageIndex; }
        catch (Exception ex) { pageIndex = displayedPageIndex; ShowError(ex); }
        finally { busy = false; cancellation.Dispose(); cancellation = null; UpdateButtons(); if (closeRequested) Close(); }
    }
    private async Task ExportAsync()
    {
        if (result == null) return;
        using var dialog = new SaveFileDialog { Title = "Salvar relatório em um novo arquivo", Filter = "Relatório CSV (*.csv)|*.csv", FileName = $"comparacao-{DateTime.Now:yyyyMMdd-HHmmss}.csv", OverwritePrompt = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (File.Exists(dialog.FileName)) { MessageBox.Show(this, "Escolha um novo nome para preservar o arquivo existente.", "Arquivo já existe"); return; }
        busy = true; cancellation = new CancellationTokenSource(); UpdateButtons();
        string oldStatus = status.Text; status.Text = "Exportando todos os intervalos…";
        try
        {
            await Task.Run(() => result.ExportCsv(dialog.FileName, cancellation.Token));
            status.Text = "Relatório CSV exportado";
        }
        catch (OperationCanceledException) { status.Text = "Exportação cancelada; nenhum relatório parcial foi salvo."; }
        catch (Exception ex) { status.Text = oldStatus; ShowError(ex); }
        finally { busy = false; cancellation.Dispose(); cancellation = null; UpdateButtons(); if (closeRequested) Close(); }
    }
    private void ShowError(Exception exception) => MessageBox.Show(this, exception.Message, "HEX / COMPARE", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}

internal sealed class DetailForm : Form
{
    private readonly ComparisonResult result;
    private readonly Difference range;
    private long relativeOffset;
    private readonly DataGridView grid = Theme.Grid();
    private readonly Label position = Theme.Label("", 10, Theme.Muted);
    private readonly Button previous = Theme.Button("← 256 bytes"), next = Theme.Button("256 bytes →");
    public DetailForm(ComparisonResult result, Difference range)
    {
        this.result = result; this.range = range;
        Text = "Explorar intervalo — HEX / COMPARE"; BackColor = Theme.Background; ForeColor = Theme.Text;
        ClientSize = new Size(850, 650); MinimumSize = new Size(700, 450); StartPosition = FormStartPosition.CenterParent;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        root.Controls.Add(Theme.Label($"Intervalo 0x{range.Offset:X} — 0x{range.Offset + range.Length - 1:X}", 17, bold: true));
        root.Controls.Add(position); root.Controls.Add(grid);
        grid.Columns.Add("offset", "OFFSET"); grid.Columns.Add("a", "BYTE A"); grid.Columns.Add("b", "BYTE B"); grid.Columns.Add("asciiA", "ASCII A"); grid.Columns.Add("asciiB", "ASCII B");
        foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        footer.Controls.Add(previous); footer.Controls.Add(next);
        var offsetInput = new TextBox { Width = 135, PlaceholderText = "Offset hex absoluto", BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(15, 6, 8, 0) };
        var jump = Theme.Button("Ir ao offset"); footer.Controls.Add(offsetInput); footer.Controls.Add(jump); root.Controls.Add(footer); Controls.Add(root);
        previous.Click += (_, _) => { relativeOffset = Math.Max(0, relativeOffset - 256); RefreshBytes(); };
        next.Click += (_, _) => { relativeOffset += 256; RefreshBytes(); };
        jump.Click += (_, _) =>
        {
            string text = offsetInput.Text.Trim(); if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text[2..];
            if (long.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out long offset) && offset >= range.Offset && offset - range.Offset < range.Length)
            { relativeOffset = offset - range.Offset; RefreshBytes(); }
            else MessageBox.Show(this, "Informe um offset hexadecimal dentro deste intervalo.");
        };
        RefreshBytes();
    }
    private void RefreshBytes()
    {
        try { RefreshBytesCore(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            grid.Rows.Clear();
            position.Text = "Arquivo alterado ou indisponível. Faça uma nova comparação para consultar os bytes.";
            previous.Enabled = next.Enabled = false;
            MessageBox.Show(this, ex.Message, "Prévia indisponível", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
    private void RefreshBytesCore()
    {
        int count = (int)Math.Min(256, range.Length - relativeOffset); long offset = range.Offset + relativeOffset;
        byte[] a = result.ReadBytes(true, offset, count), b = result.ReadBytes(false, offset, count);
        grid.Rows.Clear();
        for (int i = 0; i < count; i++)
        {
            static string Hex(byte[] bytes, int i) => i < bytes.Length ? bytes[i].ToString("X2") : "— ausente —";
            static string Ascii(byte[] bytes, int i) => i < bytes.Length ? bytes[i] >= 32 && bytes[i] <= 126 ? ((char)bytes[i]).ToString() : "·" : "—";
            grid.Rows.Add($"0x{offset + i:X10}", Hex(a, i), Hex(b, i), Ascii(a, i), Ascii(b, i));
        }
        position.Text = $"{range.Length:N0} bytes diferentes · Exibindo {relativeOffset + 1:N0}–{relativeOffset + count:N0} · — = byte ausente";
        previous.Enabled = relativeOffset > 0; next.Enabled = relativeOffset + count < range.Length;
    }
}
