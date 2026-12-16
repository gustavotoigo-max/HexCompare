namespace MarcaUi;

/// <summary>
/// Faixa de 40 px sob a linha degradê, visível só quando há versão nova. Verifica 3 s depois de abrir e a cada 6 h
/// (só no programa publicado: em Debug não consulta nada). "Atualizar agora" baixa com progresso, confere o SHA-256,
/// fecha o programa e roda o instalador, que reabre a versão nova. Sem internet, nada aparece.
/// </summary>
public sealed class FaixaAtualizacao : Panel, IControlePadrao
{
    bool IControlePadrao.AplicaNosFilhos => false;
    private readonly string _programa;
    private readonly CanalAtualizacao? _canal;
    private readonly Label _mensagem = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    private readonly FlowLayoutPanel _direita = new() { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
    private readonly BarraProgresso _barra = new() { Width = 160, Margin = new Padding(0, 10, 10, 0), Visible = false };
    private readonly Button _atualizar = new() { Text = "Atualizar agora", Tag = "primario", AutoSize = true };
    private readonly Button _novidades = new() { Text = "O que mudou", Tag = "link", AutoSize = true };
    private readonly Button _depois = new() { Text = "Depois", AutoSize = true };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 6 * 60 * 60 * 1000 };
    private VersaoNova? _nova;
    private Version? _dispensada;
    private CancellationTokenSource? _baixando;

    public FaixaAtualizacao(string programa, CanalAtualizacao? canal)
    {
        _programa = programa; _canal = canal;
        Dock = DockStyle.Top; Height = Padrao.Int("faixa-de-atualizacao", "altura"); Visible = false;
        int m = (int)Padrao.Item(1, "conteudo", "margem");
        Padding = new Padding(m, 0, m, 1);
        foreach (var b in new[] { _novidades, _depois, _atualizar }) { b.Margin = new Padding(Padrao.Int("controles", "entre-botoes") / 2, 0, 0, 0); }
        _direita.Controls.AddRange(new Control[] { _barra, _novidades, _depois, _atualizar });
        Controls.Add(_mensagem);
        Controls.Add(_direita);
        _atualizar.Click += async (_, _) => await AtualizarAsync();
        _depois.Click += (_, _) => { _dispensada = _nova?.Numero; Visible = false; };
        _novidades.Click += (_, _) => AbrirNovidades();
        _timer.Tick += async (_, _) => await VerificarAsync();
        AplicarTema();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
#if !DEBUG
        if (_canal is null) return;
        Atualizacao.LimparVersaoAnterior();
        var primeira = new System.Windows.Forms.Timer { Interval = 3000 };
        primeira.Tick += async (_, _) => { primeira.Dispose(); await VerificarAsync(); _timer.Start(); };
        primeira.Start();
#endif
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _timer.Dispose(); _baixando?.Cancel(); }
        base.Dispose(disposing);
    }

    public async Task VerificarAsync()
    {
        if (_canal is null || _baixando != null) return;
        VersaoNova? v;
        try { v = await Atualizacao.VerificarAsync(_canal, Atualizacao.VersaoAtual); }
        catch { return; } // sem internet, servidor fora etc.: tenta de novo na próxima vez
        if (IsDisposed || v is null || v.Numero == _dispensada) return;
        Mostrar(v);
    }

    /// <summary>Mostra a faixa para uma versão (também usado nas capturas de tela do padrão).</summary>
    public void Mostrar(VersaoNova v)
    {
        _nova = v;
        _mensagem.Text = $"Nova versão {v.Numero.ToString(3)} do {_programa} disponível (você usa a {Atualizacao.VersaoAtual.ToString(3)}).";
        _novidades.Visible = v.NovidadesUrl.Length > 0;
        _atualizar.Text = "Atualizar agora";
        _depois.Visible = true;
        _barra.Visible = false;
        Visible = true;
    }

    private void AbrirNovidades()
    {
        if (_nova?.NovidadesUrl is { Length: > 0 } url)
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private async Task AtualizarAsync()
    {
        if (_nova is null || _canal is null) return;
        if (_baixando != null) { _baixando.Cancel(); return; }
        _baixando = new CancellationTokenSource();
        _mensagem.Text = $"Baixando a versão {_nova.Numero.ToString(3)}…";
        _atualizar.Text = "Cancelar";
        _depois.Visible = false;
        _barra.Valor = 0; _barra.Visible = true;
        try
        {
            var arquivo = await Atualizacao.BaixarAsync(_nova, _canal.Executavel, new Progress<double>(p => _barra.Valor = p), _baixando.Token);
            _mensagem.Text = "Instalando a versão nova. O programa vai fechar e abrir de novo.";
            if (Atualizacao.Aplicar(arquivo)) { FindForm()?.Close(); Application.Exit(); return; }
            Erro("A atualização precisa da permissão de administrador.");
        }
        catch (OperationCanceledException) { Mostrar(_nova); }
        catch (ErroAtualizacao ex) { Erro(ex.Message); }
        catch { Erro("Não foi possível baixar a atualização. Verifique a internet e tente de novo."); }
        finally { _baixando?.Dispose(); _baixando = null; }
    }

    private void Erro(string texto)
    {
        _barra.Visible = false;
        _depois.Visible = true;
        _atualizar.Text = "Tentar de novo";
        _mensagem.Text = texto;
    }

    public void AplicarTema()
    {
        BackColor = Tema.Misturar(Tema.C("acao"), Tema.C("fundo"), 0.90);
        _direita.BackColor = _mensagem.BackColor = BackColor;
        _mensagem.ForeColor = Tema.C("texto");
        _mensagem.Font = Tema.Corpo;
        foreach (var b in new[] { _atualizar, _novidades, _depois }) Tema.AplicarBotao(b);
        foreach (var b in new[] { _atualizar, _novidades, _depois }) { b.Height = 28; b.MinimumSize = new Size(b.Tag as string == "link" ? 0 : 96, 28); }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var p = new Pen(Tema.C("borda"));
        e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
    }
}

/// <summary>
/// Diálogo do padrão: 480 de largura, linha degradê de 3 px no topo, padding 24, botões à direita com o principal por último.
/// <code>if (Dialogo.Confirmar(this, "Apagar 12 arquivos?", "Eles vão para a Lixeira.", "Apagar", perigo: true)) …</code>
/// </summary>
public sealed class Dialogo : Form
{
    private Dialogo(string titulo, string texto, string principal, string? secundario, bool perigo)
    {
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        int pad = Padrao.Int("dialogo", "padding");
        Width = Padrao.Int("dialogo", "largura");
        var corpo = new Panel { Dock = DockStyle.Fill, Padding = new Padding(pad) };
        var lt = new Label { Text = titulo, Tag = "tituloDialogo", AutoSize = true, MaximumSize = new Size(Width - 2 * pad, 0), Dock = DockStyle.Top };
        var lx = new Label { Text = texto, AutoSize = true, MaximumSize = new Size(Width - 2 * pad, 0), Dock = DockStyle.Top, Padding = new Padding(0, 8, 0, 0) };
        var botoes = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(0, 16, 0, 0) };
        var bp = new Button { Text = principal, Tag = perigo ? "perigo" : "primario", AutoSize = true, DialogResult = DialogResult.OK, Margin = new Padding(Padrao.Int("controles", "entre-botoes"), 0, 0, 0) };
        botoes.Controls.Add(bp);
        AcceptButton = bp;
        if (secundario != null)
        {
            var bs = new Button { Text = secundario, AutoSize = true, DialogResult = DialogResult.Cancel, Margin = Padding.Empty };
            botoes.Controls.Add(bs);
            CancelButton = bs;
        }
        corpo.Controls.Add(lx);
        corpo.Controls.Add(lt);
        corpo.Controls.Add(botoes);
        Controls.Add(corpo);
        Controls.Add(new LinhaDegrade(Padrao.Int("dialogo", "linha-topo")));
        Tema.Aplicar(this);
        Height = Padrao.Int("dialogo", "linha-topo") + pad * 2 + lt.PreferredHeight + lx.PreferredHeight + 16 + Padrao.Int("controles", "altura") + 8;
        Load += (_, _) => Tema.Arredondar(this, Tema.Marca.RaioDialogo);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var p = new Pen(Tema.C("borda"));
        e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }

    public static void Aviso(IWin32Window? dono, string titulo, string texto, string ok = "Entendi")
    {
        using var d = new Dialogo(titulo, texto, ok, null, false);
        d.ShowDialog(dono);
    }

    public static bool Confirmar(IWin32Window? dono, string titulo, string texto, string confirmar, string cancelar = "Cancelar", bool perigo = false)
    {
        using var d = new Dialogo(titulo, texto, confirmar, cancelar, perigo);
        return d.ShowDialog(dono) == DialogResult.OK;
    }
}
