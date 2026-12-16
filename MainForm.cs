using HexCompare.Core;
using MarcaUi;

namespace HexCompare;

/// <summary>Grade das diferenças no padrão (tabela da marca, hexadecimal em fonte mono).</summary>
internal static class Grade
{
    public static DataGridView Nova(params (string Nome, string Titulo, int Peso, bool Mono)[] colunas)
    {
        var g = new DataGridView
        {
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, ReadOnly = true, AllowUserToResizeRows = false,
            RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Margin = Padding.Empty,
        };
        foreach (var (nome, titulo, peso, mono) in colunas)
        {
            int i = g.Columns.Add(nome, titulo);
            g.Columns[i].FillWeight = peso;
            g.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            if (mono) g.Columns[i].DefaultCellStyle.Font = Tema.Mono;
        }
        Tema.AplicarGrade(g);
        return g;
    }

    /// <summary>Grade com o aviso "nada aqui ainda" por cima, dentro de um painel de altura própria.</summary>
    public static Panel ComAviso(DataGridView grade, Label aviso)
    {
        var painel = new Panel { Height = 320, Margin = Padding.Empty };
        grade.Dock = DockStyle.Fill;
        aviso.Dock = DockStyle.Fill; aviso.AutoSize = false; aviso.TextAlign = ContentAlignment.MiddleCenter;
        painel.Controls.Add(grade);
        painel.Controls.Add(aviso);
        aviso.BringToFront();
        return painel;
    }

    /// <summary>A grade ocupa a altura que sobra na página (no mínimo 240), sem rolar a página.</summary>
    public static void Preencher(Pilha pagina, Control painel)
    {
        void Ajustar()
        {
            if (pagina.Parent is not { } rolagem || !rolagem.Visible) return;
            int margens = (int)Padrao.Item(0, "conteudo", "margem") + (int)Padrao.Item(2, "conteudo", "margem");
            int resto = pagina.Height - painel.Height;
            int altura = Math.Max(240, rolagem.ClientSize.Height - margens - resto);
            if (altura != painel.Height) painel.Height = altura;
        }
        if (pagina.Parent is { } r) { r.Resize += (_, _) => Ajustar(); r.VisibleChanged += (_, _) => Ajustar(); }
        pagina.SizeChanged += (_, _) => Ajustar();
    }
}

/// <summary>Cartão de um arquivo: nome, tamanho e caminho, com "Escolher arquivo" ou arrastar e soltar.</summary>
internal sealed class FileCard : Cartao
{
    public string? FilePath { get; private set; }
    public event Action? Changed;
    private readonly string _titulo;
    private readonly Label filename = new() { Text = "Nenhum arquivo escolhido", Tag = "tituloDialogo", AutoSize = true, AutoEllipsis = true };
    private readonly Label detail = new() { Text = "Qualquer extensão · até 5 GB", Tag = "secundario", AutoSize = true };
    private readonly Label pathLabel = new() { Text = "Escolha um arquivo ou arraste-o para este cartão.", Tag = "dica", AutoSize = true, AutoEllipsis = true };
    private readonly Button choose = new() { Text = "Escolher arquivo", AutoSize = true };
    private readonly ToolTip tooltip = new();

    public FileCard(string titulo) : base(titulo)
    {
        _titulo = titulo;
        AllowDrop = true;
        Controls.Add(filename);
        Controls.Add(detail);
        Controls.Add(pathLabel);
        Controls.Add(choose);
        choose.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Title = "Escolher " + titulo.ToLowerInvariant(), Filter = "Todos os arquivos (*.*)|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) == DialogResult.OK) SetFile(dialog.FileName);
        };
        DragEnter += (_, e) => { if (Enabled && e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy; };
        DragDrop += (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1) SetFile(files[0]); };
    }

    internal void SetFile(string path)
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
        catch (Exception ex) { Dialogo.Aviso(FindForm(), "Não foi possível escolher o " + _titulo.ToLowerInvariant(), ex.Message); }
    }

    protected override void Dispose(bool disposing) { if (disposing) tooltip.Dispose(); base.Dispose(disposing); }
}

/// <summary>
/// HexCompare no padrão de janela (marca da compilação): seção "Comparação" (arquivos, progresso e SHA-256) e seção
/// "Diferenças" (intervalos diferentes, página a página). Toda a comparação fica em Core/Comparison.cs.
/// </summary>
public sealed class MainForm : JanelaPadrao
{
    private enum Estado { Neutro, Andamento, Iguais, Diferentes }

    private readonly FileCard fileA = new("Arquivo A"), fileB = new("Arquivo B");
    internal FileCard ArquivoA => fileA;
    internal FileCard ArquivoB => fileB;
    private readonly Button compare = new() { Text = "Comparar arquivos", Tag = "primario", AutoSize = true };
    private readonly Button cancel = new() { Text = "Cancelar", AutoSize = true };
    private readonly Button export = new() { Text = "Exportar CSV", AutoSize = true };
    private readonly Button previous = new() { Text = "Anterior", AutoSize = true }, next = new() { Text = "Próxima", AutoSize = true };
    private readonly Label status = new() { Text = "Pronto para comparar", Tag = "rotulo", AutoSize = true };
    private readonly Label progressText = new() { Text = "Escolha os dois arquivos para começar.", Tag = "secundario", AutoSize = true };
    private readonly Label totalDifferences = new() { Text = "Total de diferenças: —", Tag = "tituloDialogo", AutoSize = true };
    private readonly Label countLabel = new() { Text = "Nenhuma comparação realizada", Tag = "secundario", AutoSize = true };
    private readonly Label pageLabel = new() { Text = "Página 1", Tag = "secundario", AutoSize = true, Margin = new Padding(0, 10, 16, 0) };
    private readonly Label empty = new() { Text = "As diferenças aparecem aqui depois da comparação.", Tag = "secundario" };
    private readonly BarraProgresso progressBar = new();
    private readonly TextBox hashA = HashBox(), hashB = HashBox();
    private readonly DataGridView grid = Grade.Nova(("offset", "Offset inicial", 18, true), ("length", "Bytes", 12, false),
        ("a", "Arquivo A · hex", 35, true), ("b", "Arquivo B · hex", 35, true));
    private Estado estado;
    private ComparisonResult? result;
    private CancellationTokenSource? cancellation;
    private bool busy, closeRequested;
    private long nextOffset;
    private readonly List<long> pageStarts = [0];
    private int pageIndex;
    private int displayedPageIndex;

    public MainForm() : base("HexCompare", CanalAtualizacao.DaCompilacao("HexCompare", Program.RepositorioDatarestore))
    {
        // ---- seção Comparação: Entrada → Progresso
        var pagina = AdicionarSecao("Comparação");
        TituloPagina(pagina, "Comparar arquivos", "Byte a byte, qualquer extensão, tudo neste computador. Os arquivos não são alterados.");
        var arquivos = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = Padding.Empty, Padding = Padding.Empty };
        arquivos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        arquivos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        int entre = Padrao.Int("conteudo", "entre-cartoes");
        fileA.Margin = new Padding(0, 0, entre / 2, 0); fileB.Margin = new Padding(entre / 2, 0, 0, 0);
        arquivos.Controls.Add(fileA, 0, 0); arquivos.Controls.Add(fileB, 1, 0);
        arquivos.SizeChanged += (_, _) =>
        {
            int w = (arquivos.Width - entre) / 2;
            fileA.DefinirLargura(w); fileB.DefinirLargura(w);
        };
        pagina.Controls.Add(arquivos);

        var comparacao = new Cartao("Comparação");
        comparacao.Controls.Add(status);
        comparacao.Controls.Add(progressText);
        comparacao.Controls.Add(progressBar);
        var hashes = new Formulario();
        hashes.Linha("SHA-256 do A", hashA, BotaoCopiar(hashA));
        hashes.Linha("SHA-256 do B", hashB, BotaoCopiar(hashB));
        comparacao.Controls.Add(hashes);
        var acoes = new Panel { Height = Padrao.Int("controles", "altura"), Margin = Padding.Empty };
        var botoes = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
        compare.Margin = new Padding(Padrao.Int("controles", "entre-botoes"), 0, 0, 0); cancel.Margin = Padding.Empty;
        botoes.Controls.Add(compare); botoes.Controls.Add(cancel);
        acoes.Controls.Add(new Label { Text = "Limite de 5 GB por arquivo · SHA-256 dos dois arquivos", Tag = "dica", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });
        acoes.Controls.Add(botoes);
        comparacao.Controls.Add(acoes);
        pagina.Controls.Add(comparacao);

        // ---- seção Diferenças: Resultados
        var resultados = AdicionarSecao("Diferenças");
        TituloPagina(resultados, "Diferenças", "Intervalos de bytes diferentes, pelo offset. Dois cliques num intervalo abrem os bytes.");
        var cartao = new Cartao("Resultado");
        cartao.Controls.Add(totalDifferences);
        cartao.Controls.Add(countLabel);
        var painelGrade = Grade.ComAviso(grid, empty);
        cartao.Controls.Add(painelGrade);
        var rodape = new Panel { Height = Padrao.Int("controles", "altura"), Margin = Padding.Empty };
        var paginas = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
        int eb = Padrao.Int("controles", "entre-botoes");
        export.Margin = new Padding(eb, 0, 0, 0);
        next.Margin = new Padding(eb, 0, 0, 0); previous.Margin = Padding.Empty;
        paginas.Controls.Add(export); paginas.Controls.Add(next); paginas.Controls.Add(previous); paginas.Controls.Add(pageLabel);
        rodape.Controls.Add(new Label { Text = "Prévia de até 16 bytes por intervalo", Tag = "dica", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });
        rodape.Controls.Add(paginas);
        cartao.Controls.Add(rodape);
        resultados.Controls.Add(cartao);
        Grade.Preencher(resultados, painelGrade);

        Rodape.Status.Text = "Pronto";
        compare.Click += async (_, _) => await CompareAsync(); cancel.Click += (_, _) => cancellation?.Cancel();
        export.Click += async (_, _) => await ExportAsync();
        next.Click += async (_, _) => { pageIndex++; if (pageStarts.Count <= pageIndex) pageStarts.Add(nextOffset); await LoadPageAsync(); };
        previous.Click += async (_, _) => { pageIndex--; await LoadPageAsync(); };
        fileA.Changed += Reset; fileB.Changed += Reset;
        grid.CellDoubleClick += (_, e) => { if (!busy && result != null && e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is Difference range) using (var d = new DetailForm(result, range)) d.ShowDialog(this); };
        FormClosing += (_, e) =>
        {
            if (busy) { closeRequested = true; cancellation?.Cancel(); e.Cancel = true; }
            else result?.Dispose();
        };
        Tema.Mudou += PintarEstado;
        UpdateButtons();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);   // aplica o tema
        PintarEstado();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Tema.Mudou -= PintarEstado;
        base.OnFormClosed(e);
    }

    /// <summary>Cores do resultado (o tema volta as cores ao padrão quando muda; aqui elas são refeitas).</summary>
    private void PintarEstado()
    {
        var cor = estado switch
        {
            Estado.Iguais => Tema.C("sucesso"),
            Estado.Diferentes => Tema.C("aviso"),
            Estado.Andamento => Tema.C("acao"),
            _ => Tema.C("texto"),
        };
        status.ForeColor = cor;
        totalDifferences.ForeColor = estado == Estado.Neutro ? Tema.C("texto-suave") : cor;
    }

    private void Definir(Estado e) { estado = e; PintarEstado(); }

    private static TextBox HashBox() => new() { ReadOnly = true, Text = "Aguardando a comparação…" };

    private Button BotaoCopiar(TextBox hash)
    {
        var copy = new Button { Text = "Copiar", AutoSize = true };
        copy.Click += (_, _) =>
        {
            if (hash.Text.Length != 64) return;
            try { Clipboard.SetText(hash.Text); Rodape.Status.Text = "SHA-256 copiado."; } catch (Exception ex) { ShowError(ex); }
        };
        return copy;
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
        empty.Text = "As diferenças aparecem aqui depois da comparação.";
        status.Text = "Pronto para comparar";
        progressText.Text = "Escolha os dois arquivos e clique em Comparar arquivos.";
        countLabel.Text = "Nenhuma comparação realizada"; hashA.Text = hashB.Text = "Aguardando a comparação…";
        totalDifferences.Text = "Total de diferenças: —";
        Definir(Estado.Neutro);
        progressBar.Valor = 0; pageStarts.Clear(); pageStarts.Add(0); pageIndex = displayedPageIndex = 0; nextOffset = 0; pageLabel.Text = "Página 1";
        Rodape.Status.Text = "Pronto";
        UpdateButtons();
    }

    internal async Task CompareAsync()
    {
        Reset(); busy = true; cancellation = new CancellationTokenSource(); UpdateButtons();
        status.Text = "Comparando e calculando o SHA-256…"; Definir(Estado.Andamento);
        Rodape.Status.Text = "Comparando…";
        empty.Text = "Lendo os arquivos em blocos. Aguarde…";
        var reporter = new Progress<ComparisonProgress>(p =>
        {
            // o Progress entrega pela fila da janela: um aviso atrasado não pode sobrescrever o resultado final
            if (result != null || !busy) return;
            progressBar.Valor = p.Total == 0 ? 1 : (double)p.Processed / p.Total;
            totalDifferences.Text = $"Total de diferenças: {p.Different:N0}";
            countLabel.Text = "Contagem em andamento · cada byte diferente conta como 1 diferença";
            double speed = p.Elapsed.TotalSeconds > 0 ? p.Processed / p.Elapsed.TotalSeconds : 0;
            progressText.Text = $"{SizeText(p.Processed)} de {SizeText(p.Total)}  ·  {SizeText((long)speed)}/s  ·  {p.Different:N0} bytes diferentes  ·  {p.Elapsed:hh\\:mm\\:ss}";
        });
        try
        {
            result = await Task.Run(() => ComparisonEngine.Compare(fileA.FilePath!, fileB.FilePath!, reporter, cancellation.Token));
            status.Text = result.Different == 0 ? "Arquivos idênticos" : "Arquivos diferentes";
            Definir(result.Different == 0 ? Estado.Iguais : Estado.Diferentes);
            hashA.Text = result.HashA; hashB.Text = result.HashB; progressBar.Valor = 1;
            totalDifferences.Text = $"Total de diferenças: {result.Different:N0}";
            countLabel.Text = $"{result.Different:N0} bytes diferentes em {result.RangeCount:N0} intervalos · 1 diferença = 1 byte";
            progressText.Text = $"{SizeText(result.Total)} comparados  ·  {result.Elapsed.TotalSeconds:0.00} s  ·  SHA-256 calculado para os dois arquivos";
            Rodape.Status.Text = status.Text;
            await PopulatePageAsync();
            Diag("antes");
            if (result.Different > 0) Menu.Selecionar(1);   // mostra a lista de diferenças
            Diag("depois");
            var t = new System.Windows.Forms.Timer { Interval = 1000 };
            int n = 0;
            t.Tick += (_, _) => { Diag("tick " + n + " " + DateTime.Now.ToString("HH:mm:ss.fff")); if (++n > 25) t.Dispose(); };
            if (Environment.GetEnvironmentVariable("HEXDIAG") == "1") t.Start();
        }
        catch (OperationCanceledException) { Reset(); status.Text = "Comparação cancelada"; empty.Text = "A comparação foi cancelada. Você pode começar de novo."; progressText.Text = "Nenhum resultado parcial foi mantido."; }
        catch (Exception ex) { Reset(); status.Text = "Não foi possível concluir"; empty.Text = "Confira os arquivos e tente de novo."; progressText.Text = "Comparação não concluída."; ShowError(ex); }
        finally { busy = false; cancellation?.Dispose(); cancellation = null; UpdateButtons(); Diag("fim " + DateTime.Now.ToString("HH:mm:ss.fff")); if (closeRequested) Close(); }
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
        finally { busy = false; cancellation?.Dispose(); cancellation = null; UpdateButtons(); if (closeRequested) Close(); }
    }

    private async Task ExportAsync()
    {
        if (result == null) return;
        using var dialog = new SaveFileDialog { Title = "Salvar o relatório num arquivo novo", Filter = "Relatório CSV (*.csv)|*.csv", FileName = $"comparacao-{DateTime.Now:yyyyMMdd-HHmmss}.csv", OverwritePrompt = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (File.Exists(dialog.FileName)) { Dialogo.Aviso(this, "Arquivo já existe", "Escolha um nome novo, para o arquivo existente ser preservado."); return; }
        busy = true; cancellation = new CancellationTokenSource(); UpdateButtons();
        Rodape.Status.Text = "Exportando todos os intervalos…";
        try
        {
            await Task.Run(() => result.ExportCsv(dialog.FileName, cancellation.Token));
            Rodape.Status.Text = "Relatório CSV exportado";
        }
        catch (OperationCanceledException) { Rodape.Status.Text = "Exportação cancelada; nenhum relatório parcial foi salvo."; }
        catch (Exception ex) { Rodape.Status.Text = "Pronto"; ShowError(ex); }
        finally { busy = false; cancellation?.Dispose(); cancellation = null; UpdateButtons(); if (closeRequested) Close(); }
    }

    private void Diag(string m) { if (Environment.GetEnvironmentVariable("HEXDIAG") == "1") Console.WriteLine($"DIAG {m}: [{totalDifferences.Text}] h={totalDifferences.IsHandleCreated} cache={typeof(Control).GetField("_text", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(totalDifferences)} res={result?.Different}"); }

    private void ShowError(Exception exception) => Dialogo.Aviso(this, "Não foi possível concluir", exception.Message);
}

/// <summary>Explorador de um intervalo: bytes em hexadecimal e ASCII, de 256 em 256, com "Ir ao offset".</summary>
internal sealed class DetailForm : JanelaPadrao
{
    private readonly ComparisonResult result;
    private readonly Difference range;
    private long relativeOffset;
    private readonly DataGridView grid = Grade.Nova(("offset", "Offset", 24, true), ("a", "Byte A", 19, true), ("b", "Byte B", 19, true),
        ("asciiA", "ASCII A", 19, true), ("asciiB", "ASCII B", 19, true));
    private readonly Label position = new() { Tag = "secundario", AutoSize = true };
    private readonly Button previous = new() { Text = "256 anteriores", AutoSize = true }, next = new() { Text = "256 seguintes", AutoSize = true };

    public DetailForm(ComparisonResult result, Difference range) : base("HexCompare · Explorar intervalo")
    {
        this.result = result; this.range = range;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(Math.Max(MinimumSize.Width, 980), Math.Max(MinimumSize.Height, 720));
        var p = Conteudo;
        TituloPagina(p, $"Intervalo 0x{range.Offset:X} a 0x{range.Offset + range.Length - 1:X}", "Bytes dos dois arquivos neste intervalo. — indica um byte que só existe no arquivo maior.");
        var cartao = new Cartao("Bytes");
        cartao.Controls.Add(position);
        var painel = Grade.ComAviso(grid, new Label { Visible = false });
        cartao.Controls.Add(painel);
        var barra = new Panel { Height = Padrao.Int("controles", "altura"), Margin = Padding.Empty };
        var navegar = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        previous.Margin = new Padding(0, 0, Padrao.Int("controles", "entre-botoes"), 0); next.Margin = Padding.Empty;
        navegar.Controls.Add(previous); navegar.Controls.Add(next);
        var ir = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var offsetInput = new Campo(new TextBox { PlaceholderText = "Offset hexadecimal" }) { Width = 180, Margin = new Padding(0, 0, Padrao.Int("controles", "entre-botoes"), 0) };
        var jump = new Button { Text = "Ir ao offset", AutoSize = true, Margin = Padding.Empty };
        ir.Controls.Add(offsetInput); ir.Controls.Add(jump);
        barra.Controls.Add(navegar); barra.Controls.Add(ir);
        cartao.Controls.Add(barra);
        p.Controls.Add(cartao);
        Grade.Preencher(p, painel);

        previous.Click += (_, _) => { relativeOffset = Math.Max(0, relativeOffset - 256); RefreshBytes(); };
        next.Click += (_, _) => { relativeOffset += 256; RefreshBytes(); };
        jump.Click += (_, _) =>
        {
            string text = offsetInput.Controle.Text.Trim(); if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text[2..];
            if (long.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out long offset) && offset >= range.Offset && offset - range.Offset < range.Length)
            { relativeOffset = offset - range.Offset; RefreshBytes(); }
            else Dialogo.Aviso(this, "Offset fora do intervalo", "Informe um offset hexadecimal dentro deste intervalo.");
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
            Dialogo.Aviso(this, "Prévia indisponível", ex.Message);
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
        position.Text = $"{range.Length:N0} bytes diferentes · mostrando do {relativeOffset + 1:N0}º ao {relativeOffset + count:N0}º";
        previous.Enabled = relativeOffset > 0; next.Enabled = relativeOffset + count < range.Length;
    }
}
