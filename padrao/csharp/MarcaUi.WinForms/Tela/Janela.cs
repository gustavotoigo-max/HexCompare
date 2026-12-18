using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MarcaUi;

/// <summary>
/// Janela principal do padrão (PADRAO-DE-JANELA.md), sem a barra do Windows:
/// cabeçalho 48 (logotipo + nome) → linha degradê 2 → faixa de atualização 40 → [menu 232] + conteúdo → rodapé 32.
/// Mantém arrastar (com Aero Snap), dois cliques para maximizar, redimensionar pelas bordas (6 px),
/// cantos arredondados e sombra do Windows 11.
///
/// <code>
/// var j = new JanelaPadrao("Gerador de Listagem", CanalAtualizacao.DaCompilacao("GeradorListagem", "gustavotoigo-max/GeradorListagem-download"));
/// var pagina = j.AdicionarSecao("Listagem");
/// pagina.Controls.Add(...);
/// Application.Run(j);
/// </code>
/// </summary>
public class JanelaPadrao : Form
{
    private const int WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84, WM_NCACTIVATE = 0x86;
    private const int HTCLIENT = 1, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14,
        HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
    internal const int HTTRANSPARENT = -1;

    public Cabecalho Cabecalho { get; }
    public FaixaAtualizacao FaixaAtualizacao { get; }
    public MenuLateral Menu { get; }
    public Rodape Rodape { get; }
    public string Programa { get; }
    private PainelLicenca? _licenca;
    private readonly Panel _paginas = new() { Dock = DockStyle.Fill };
    private readonly List<Panel> _secoes = new();

    public JanelaPadrao(string programa, CanalAtualizacao? canal = null)
    {
        Text = programa;
        Programa = programa;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Recursos.IconeDoPrograma;

        var minimo = new Size((int)Padrao.Item(0, "janela", "minima"), (int)Padrao.Item(1, "janela", "minima"));
        var inicial = new Size((int)Padrao.Item(0, "janela", "inicial"), (int)Padrao.Item(1, "janela", "inicial"));
        var area = Screen.PrimaryScreen?.WorkingArea.Size ?? inicial;
        var limite = Padrao.Num("janela", "limite-tela");
        MinimumSize = minimo;
        Size = new Size(Math.Min(inicial.Width, (int)(area.Width * limite)), Math.Min(inicial.Height, (int)(area.Height * limite)));

        Cabecalho = new Cabecalho(this, programa);
        FaixaAtualizacao = new FaixaAtualizacao(programa, canal);
        Menu = new MenuLateral { Visible = false };
        Rodape = new Rodape();
        Menu.Escolhido += MostrarSecao;

        // ordem do Dock: o último adicionado encaixa primeiro
        Controls.Add(_paginas);
        Controls.Add(Menu);
        Controls.Add(new Borda { Dock = DockStyle.Left, Width = 5 });
        Controls.Add(new Borda { Dock = DockStyle.Right, Width = 5 });
        Controls.Add(Rodape);
        Controls.Add(FaixaAtualizacao);
        Controls.Add(new LinhaDegrade(Padrao.Int("linha-de-destaque", "altura")));
        Controls.Add(Cabecalho);
        Conteudo = NovaPagina();
        Tema.Mudou += () => Tema.Aplicar(this);
    }

    /// <summary>Página única (ou a primeira seção). Margem 24, cartões empilhados com 16 entre eles.</summary>
    public Pilha Conteudo { get; }

    private Pilha NovaPagina()
    {
        int m = (int)Padrao.Item(0, "conteudo", "margem");
        var rolagem = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = _secoes.Count == 0 };
        // margem 24 em volta (a de baixo vem do espaço livre no fim da rolagem)
        var pilha = new PilhaDeCartoes { Location = new Point(m, m) };
        rolagem.Controls.Add(pilha);
        rolagem.Controls.Add(new Panel { Size = new Size(1, m), Tag = "transparente" });
        void Posicionar()
        {
            pilha.DefinirLargura(Math.Max(0, rolagem.ClientSize.Width - 2 * m));
            rolagem.Controls[1].Location = new Point(0, pilha.Bottom);
        }
        rolagem.Resize += (_, _) => Posicionar();
        pilha.SizeChanged += (_, _) => Posicionar();
        _paginas.Controls.Add(rolagem);
        _secoes.Add(rolagem);
        return pilha;
    }

    /// <summary>Mais uma seção no menu lateral; o menu aparece a partir da segunda.</summary>
    public Pilha AdicionarSecao(string texto, Image? icone = null)
    {
        var pagina = Menu.Quantidade == 0 ? Conteudo : NovaPagina();
        Menu.Adicionar(texto, icone);
        AtualizarMenu();
        return pagina;
    }

    private void AtualizarMenu() => Menu.Visible = Menu.Quantidade >= 2 && _licenca is not { Visible: true };

    /// <summary>
    /// Só na versão Nexotool: cobre o menu e as páginas até a licença do site ficar ativa (ativação com e-mail e chave
    /// do site, licença liberada por cupom). Na Datarestore não faz nada. Chame antes de mostrar a janela.
    /// </summary>
    public void ExigirLicenca(string produtoId)
    {
        if (!Licenca.Licenciamento.Exigida || _licenca != null) return;
        _licenca = new PainelLicenca(this, produtoId, Programa);
        _licenca.VisibleChanged += (_, _) => AtualizarMenu();
        Controls.Add(_licenca);
        _licenca.BringToFront(); // encaixa por último no Dock: ocupa o lugar do menu e das páginas
        AtualizarMenu();
    }

    /// <summary>Licença liberada agora (sempre true na Datarestore). Confira antes de operações protegidas.</summary>
    public bool LicencaLiberada => _licenca is null || _licenca.Guarda.Autorizada;

    /// <summary>
    /// Confere de novo a licença, sem rede, antes de uma ação importante (salvar, exportar, recuperar). Sempre true na
    /// Datarestore. Se a licença não vale mais, o painel da licença volta e devolve false:
    /// <c>if (!ConfirmarLicenca()) return;</c>
    /// </summary>
    public bool ConfirmarLicenca() => _licenca is null || _licenca.Guarda.Confirmar();

    /// <summary>Licença do site (null na Datarestore ou antes de <see cref="ExigirLicenca"/>).</summary>
    public Licenca.LicencaSite? GuardaLicenca => _licenca?.Guarda;

    private void MostrarSecao(int i)
    {
        for (int k = 0; k < _secoes.Count; k++) _secoes[k].Visible = k == i;
    }

    /// <summary>Título 22/600 e subtítulo da página.</summary>
    public static void TituloPagina(Pilha pagina, string titulo, string subtitulo = "")
    {
        pagina.Controls.Add(new Label { Text = titulo, Tag = "tituloPagina", AutoSize = true });
        if (subtitulo.Length > 0) pagina.Controls.Add(new Label { Text = subtitulo, Tag = "subtitulo", AutoSize = true });
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Tema.Aplicar(this);
    }

    // ------------------------------------------------------------------ moldura sem a barra do Windows
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MARGINS { public int Left, Right, Top, Bottom; }
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS m);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            var m = new MARGINS { Bottom = 1 }; // 1 px de vidro mantém a sombra do Windows
            DwmExtendFrameIntoClientArea(Handle, ref m);
            int redondo = 2; // DWMWCP_ROUND (Windows 11)
            DwmSetWindowAttribute(Handle, 33, ref redondo, sizeof(int));
            int escuro = Tema.Marca.Escuro ? 1 : 0;
            DwmSetWindowAttribute(Handle, 20, ref escuro, sizeof(int));
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0020);
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
        {
            if (IsZoomed(Handle))
            {
                int pad = GetSystemMetricsForDpi(92, (uint)DeviceDpi);
                int fx = GetSystemMetricsForDpi(32, (uint)DeviceDpi) + pad, fy = GetSystemMetricsForDpi(33, (uint)DeviceDpi) + pad;
                var r = Marshal.PtrToStructure<RECT>(m.LParam);
                r.Left += fx; r.Top += fy; r.Right -= fx; r.Bottom -= fy;
                Marshal.StructureToPtr(r, m.LParam, false);
            }
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == WM_NCACTIVATE) { m.LParam = new IntPtr(-1); base.WndProc(ref m); return; }
        if (m.Msg == WM_NCHITTEST)
        {
            long lp = m.LParam.ToInt64();
            var pt = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            if (!IsZoomed(Handle))
            {
                int b = (int)Math.Round(Padrao.Num("janela", "faixa-redimensionar") * DeviceDpi / 96.0);
                bool l = pt.X < b, r = pt.X >= ClientSize.Width - b, t = pt.Y < b, bo = pt.Y >= ClientSize.Height - b;
                int code = t && l ? HTTOPLEFT : t && r ? HTTOPRIGHT : bo && l ? HTBOTTOMLEFT : bo && r ? HTBOTTOMRIGHT :
                    l ? HTLEFT : r ? HTRIGHT : t ? HTTOP : bo ? HTBOTTOM : 0;
                if (code != 0) { m.Result = (IntPtr)code; return; }
            }
            m.Result = (IntPtr)(pt.Y >= 0 && pt.Y < Cabecalho.Bottom ? HTCAPTION : HTCLIENT);
            return;
        }
        base.WndProc(ref m);
    }

    /// <summary>Faixa invisível nas laterais: a borda de redimensionar não fica coberta pelo conteúdo.</summary>
    private sealed class Borda : Panel, IControlePadrao
    {
        public void AplicarTema() => BackColor = Tema.C("fundo");
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST) { m.Result = (IntPtr)HTTRANSPARENT; return; }
            base.WndProc(ref m);
        }
    }
}

/// <summary>
/// Pilha vertical do padrão (página e interior dos cartões): os filhos entram de cima para baixo, na ordem em que são
/// adicionados, e ocupam a largura toda. Rótulos e botões com AutoSize mantêm a largura natural (rótulos quebram linha
/// na largura da pilha). Use o Tag "natural" para manter qualquer controle na largura própria.
/// </summary>
public class Pilha : FlowLayoutPanel
{
    public Pilha()
    {
        FlowDirection = FlowDirection.TopDown; WrapContents = false; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Padding.Empty; Padding = Padding.Empty;
        ControlAdded += (_, _) => AjustarTodos();
        ControlRemoved += (_, _) => AjustarTodos();
        SizeChanged += (_, _) => AjustarTodos();
    }

    private void AjustarTodos() { foreach (Control c in Controls) Ajustar(c); }

    /// <summary>Largura fixa da pilha (a página chama ao redimensionar).</summary>
    public void DefinirLargura(int largura)
    {
        MinimumSize = new Size(largura, 0);
        MaximumSize = new Size(largura, 0);
        AjustarTodos();
    }

    protected virtual int Espaco(Control c) => Padrao.Int("formulario", "entre-linhas");

    private void Ajustar(Control c)
    {
        int w = Math.Max(0, (MaximumSize.Width > 0 ? MaximumSize.Width : ClientSize.Width) - Padding.Horizontal);
        if (w <= 0) return;
        c.Margin = new Padding(0, 0, 0, Controls.GetChildIndex(c) == Controls.Count - 1 ? 0 : Espaco(c));
        if (c.Tag as string == "natural" || c is Button || c is CheckBox || c is RadioButton) return;
        if (c is Label { AutoSize: true } l) { l.MaximumSize = new Size(w, 0); return; }
        if (c is Pilha p) { p.DefinirLargura(w); return; }
        if (c.AutoSize && c is not TextBoxBase) { c.MinimumSize = new Size(w, c.MinimumSize.Height); c.MaximumSize = new Size(w, 0); }
        else c.Width = w;
    }
}

/// <summary>Página: cartões empilhados com 16 px entre eles.</summary>
public sealed class PilhaDeCartoes : Pilha
{
    protected override int Espaco(Control c)
    {
        int i = Controls.GetChildIndex(c);
        var proximo = i + 1 < Controls.Count ? Controls[i + 1] : null;
        if (c is Cartao) return Padrao.Int("conteudo", "entre-cartoes");
        // título → subtítulo: 4; título ou subtítulo → primeiro cartão: 16
        return proximo is Label { Tag: "subtitulo" } ? 4 : Padrao.Int("conteudo", "titulo-ao-primeiro-cartao");
    }
}

/// <summary>Logotipo, ícone e recursos da marca da compilação.</summary>
public static class Recursos
{
    private static Stream? S(string nome) => typeof(Recursos).Assembly.GetManifestResourceStream("MarcaUi." + nome);
    public static Icon? Icone => S("icone.ico") is { } s ? new Icon(s) : null;

    /// <summary>Ícone do próprio programa (ApplicationIcon do .exe, um por programa e marca); sem ele, o da marca.</summary>
    public static Icon? IconeDoPrograma
    {
        get
        {
            try { if (Environment.ProcessPath is { } p && Icon.ExtractAssociatedIcon(p) is { } i) return i; } catch { }
            return Icone;
        }
    }
    private static Image? _logo;
    public static Image? Logo => _logo ??= S("logo-cabecalho.png") is { } s ? Image.FromStream(s) : null;
}

/// <summary>Cabeçalho escuro de borda a borda: logotipo, traço, nome do programa, ações extras e botões da janela.</summary>
public sealed class Cabecalho : Panel, IControlePadrao
{
    bool IControlePadrao.AplicaNosFilhos => false;
    private readonly Form _janela;
    private readonly string _programa;
    private readonly FlowLayoutPanel _direita = new() { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly FlowLayoutPanel _extras = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 0, 8, 0), Padding = Padding.Empty };
    private readonly BotaoJanela _max;

    public Cabecalho(Form janela, string programa)
    {
        _janela = janela; _programa = programa;
        Dock = DockStyle.Top; Height = Padrao.Int("cabecalho", "altura");
        DoubleBuffered = true;
        Controls.Add(_direita);
        _direita.Controls.Add(new BotaoJanela(BotaoJanela.Tipo.Fechar, janela.Close));
        _max = new BotaoJanela(BotaoJanela.Tipo.Maximizar, () => janela.WindowState = janela.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized);
        _direita.Controls.Add(_max);
        _direita.Controls.Add(new BotaoJanela(BotaoJanela.Tipo.Minimizar, () => janela.WindowState = FormWindowState.Minimized));
        _direita.Controls.Add(_extras);
        janela.Resize += (_, _) => _max.Restaurar = janela.WindowState == FormWindowState.Maximized;
        AplicarTema();
    }

    /// <summary>Ação extra no cabeçalho, antes dos botões da janela (ex.: Configurações).</summary>
    public void AdicionarAcao(Control c)
    {
        c.Margin = new Padding(4, (Height - c.Height) / 2, 4, 0);
        _extras.Controls.Add(c);
    }

    public void AplicarTema()
    {
        BackColor = Tema.C("cabecalho");
        _direita.BackColor = _extras.BackColor = BackColor;
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = (IntPtr)JanelaPadrao.HTTRANSPARENT; return; } // área livre = barra de título
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tema.C("cabecalho"));
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float escala = DeviceDpi / 96f;
        int x = (int)(Padrao.Num("cabecalho", "margem-esquerda") * escala);
        int alturaLogo = (int)(Padrao.Num("cabecalho", "logotipo-altura") * escala);
        if (Recursos.Logo is { } logo)
        {
            int largura = logo.Width * alturaLogo / logo.Height;
            g.DrawImage(logo, new Rectangle(x, (Height - alturaLogo) / 2, largura, alturaLogo));
            x += largura + (int)(12 * escala);
        }
        int alturaTraco = (int)(16 * escala);
        using (var p = new Pen(Color.FromArgb(72, 255, 255, 255))) g.DrawLine(p, x, (Height - alturaTraco) / 2, x, (Height + alturaTraco) / 2);
        x += (int)(12 * escala);
        var limite = Math.Max(0, _direita.Left - x - 8);
        TextRenderer.DrawText(g, _programa, Tema.Rotulo, new Rectangle(x, 0, limite, Height), Tema.TextoSobreCabecalho,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Minimizar, maximizar/restaurar e fechar: 46 × 34, traço fino branco; fechar fica vermelho no hover.</summary>
public sealed class BotaoJanela : Control
{
    public enum Tipo { Minimizar, Maximizar, Fechar }
    private readonly Tipo _tipo;
    private bool _sobre, _apertado, _restaurar;
    private static readonly ToolTip Dicas = new();

    public bool Restaurar
    {
        get => _restaurar;
        set { _restaurar = value; Dicas.SetToolTip(this, _tipo == Tipo.Maximizar ? (value ? "Restaurar" : "Maximizar") : Dicas.GetToolTip(this)); Invalidate(); }
    }

    public BotaoJanela(Tipo tipo, Action clique)
    {
        _tipo = tipo;
        Size = new Size(Padrao.Int("cabecalho", "botoes-janela", "largura"), Padrao.Int("cabecalho", "botoes-janela", "altura"));
        Margin = Padding.Empty; TabStop = false; Cursor = Cursors.Default;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Dicas.SetToolTip(this, tipo switch { Tipo.Minimizar => "Minimizar", Tipo.Maximizar => "Maximizar", _ => "Fechar" });
        Click += (_, _) => clique();
    }

    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = false; _apertado = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _apertado = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _apertado = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var fundo = Tema.C("cabecalho");
        if (_tipo == Tipo.Fechar && (_sobre || _apertado)) fundo = _apertado ? ControlPaint.Dark(Tema.C("erro"), 0.1f) : Tema.C("erro");
        else if (_sobre || _apertado) fundo = Tema.Misturar(fundo, Color.White, _apertado ? 0.18 : 0.10);
        g.Clear(fundo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float esc = DeviceDpi / 96f;
        float m = (float)Padrao.Num("cabecalho", "botoes-janela", "icone") / 2 * esc;
        using var pen = new Pen(Color.White, (float)Padrao.Num("cabecalho", "botoes-janela", "traco") * esc) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = Width / 2f, cy = Height / 2f;
        switch (_tipo)
        {
            case Tipo.Minimizar: g.DrawLine(pen, cx - m, cy, cx + m, cy); break;
            case Tipo.Fechar: g.DrawLine(pen, cx - m, cy - m, cx + m, cy + m); g.DrawLine(pen, cx + m, cy - m, cx - m, cy + m); break;
            case Tipo.Maximizar when !_restaurar: g.DrawRectangle(pen, cx - m, cy - m, 2 * m, 2 * m); break;
            default:
                g.DrawRectangle(pen, cx - m, cy - m + 2 * esc, 2 * m - 2 * esc, 2 * m - 2 * esc);
                g.DrawLines(pen, new[] { new PointF(cx - m + 2 * esc, cy - m), new PointF(cx + m, cy - m), new PointF(cx + m, cy + m - 2 * esc) });
                break;
        }
    }
}

/// <summary>Linha degradê da marca (2 px sob o cabeçalho; 3 px no topo dos diálogos).</summary>
public sealed class LinhaDegrade : Control, IControlePadrao
{
    public LinhaDegrade(int altura)
    {
        Dock = DockStyle.Top; Height = altura;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public void AplicarTema() => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0) return;
        using var b = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), Tema.Marca.DegradeInicio, Tema.Marca.DegradeFim, 0f);
        e.Graphics.FillRectangle(b, ClientRectangle);
    }
}

/// <summary>Barra de progresso do padrão: 8 px, raio 4, trilho na cor da borda, preenchimento degradê.</summary>
public sealed class BarraProgresso : Control, IControlePadrao
{
    private double _valor;
    public double Valor { get => _valor; set { _valor = Math.Clamp(value, 0, 1); Invalidate(); } }

    public BarraProgresso()
    {
        Height = Padrao.Int("barra-de-progresso", "altura");
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    public void AplicarTema() => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int raio = Padrao.Int("barra-de-progresso", "raio");
        var r = new Rectangle(0, (Height - Padrao.Int("barra-de-progresso", "altura")) / 2, Width - 1, Padrao.Int("barra-de-progresso", "altura") - 1);
        using (var trilho = Tema.Retangulo(r, raio)) using (var b = new SolidBrush(Tema.C("borda"))) g.FillPath(b, trilho);
        int w = (int)(r.Width * _valor);
        if (w < 2) return;
        var cheio = new Rectangle(r.X, r.Y, w, r.Height);
        using var caminho = Tema.Retangulo(cheio, raio);
        using var gb = new LinearGradientBrush(new Rectangle(r.X, r.Y, Math.Max(1, r.Width), r.Height), Tema.Marca.DegradeInicio, Tema.Marca.DegradeFim, 0f);
        g.FillPath(gb, caminho);
    }
}

/// <summary>
/// Cartão do padrão: superfície, borda de 1 px, raio da marca, padding 20; título opcional em rótulo de seção.
/// Os controles entram de cima para baixo na ordem em que são adicionados (é uma <see cref="Pilha"/>).
/// </summary>
public class Cartao : Pilha, IControlePadrao
{
    public Label? Titulo { get; }

    public Cartao(string titulo = "")
    {
        Padding = new Padding(Padrao.Int("cartao", "padding"));
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        if (titulo.Length > 0)
        {
            Titulo = new Label { Text = titulo.ToUpperInvariant(), Tag = "rotuloSecao", AutoSize = true };
            Controls.Add(Titulo);
        }
    }

    public void AplicarTema() { BackColor = Tema.C("superficie"); Invalidate(); }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Tema.C("fundo"));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var caminho = Tema.Retangulo(r, Tema.Marca.RaioCartao);
        using (var b = new SolidBrush(Tema.C("superficie"))) g.FillPath(b, caminho);
        using (var p = new Pen(Tema.C("borda"))) g.DrawPath(p, caminho);
    }
}

/// <summary>Formulário do padrão: coluna de rótulos de 150 px, 12 px entre linhas, campo ocupa o resto.</summary>
public sealed class Formulario : TableLayoutPanel
{
    public Formulario()
    {
        ColumnCount = 2; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Padrao.Int("formulario", "coluna-de-rotulos")));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Margin = Padding.Empty; Padding = Padding.Empty;
    }

    /// <summary>Campo com um botão à direita (ex.: pasta + "Escolher…"), 10 px entre eles.</summary>
    public void Linha(string rotulo, Control campo, Button botao)
    {
        var grade = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Padding = Padding.Empty };
        grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grade.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var moldura = Moldurar(campo);
        moldura.Dock = DockStyle.Fill;
        moldura.Margin = new Padding(0, 0, Padrao.Int("controles", "entre-botoes"), 0);
        botao.Margin = Padding.Empty;
        grade.Controls.Add(moldura, 0, 0);
        grade.Controls.Add(botao, 1, 0);
        Linha(rotulo, grade);
    }

    private static Control Moldurar(Control c) => c is TextBox { Multiline: false } or ComboBox ? new Campo(c) : c;

    public void Linha(string rotulo, Control campo)
    {
        campo = Moldurar(campo);
        int r = RowCount++;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        int entre = Padrao.Int("formulario", "entre-linhas");
        Controls.Add(new Label { Text = rotulo, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 12, entre) }, 0, r);
        campo.Margin = new Padding(0, 0, 0, entre);
        campo.Dock = campo is CheckBox or RadioButton or Button ? DockStyle.None : DockStyle.Fill;
        Controls.Add(campo, 1, r);
    }
}

/// <summary>Rodapé escuro: status à esquerda, conta/licença e versão à direita.</summary>
public sealed class Rodape : Panel, IControlePadrao
{
    bool IControlePadrao.AplicaNosFilhos => false;
    public Label Status { get; } = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Text = "Pronto", Tag = "rodape" };
    public Label Conta { get; } = new() { Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Tag = "rodape", Padding = new Padding(0, 9, 16, 0) };
    public Label Versao { get; } = new() { Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Tag = "rodape", Padding = new Padding(0, 9, 0, 0) };

    public Rodape()
    {
        Dock = DockStyle.Bottom; Height = Padrao.Int("rodape", "altura");
        int m = (int)Padrao.Item(1, "conteudo", "margem");
        Padding = new Padding(m, 0, m, 0);
        Versao.Text = "v" + Atualizacao.VersaoAtual.ToString(3);
        Controls.Add(Status);
        Controls.Add(Conta);
        Controls.Add(Versao);
        AplicarTema();
    }

    public void AplicarTema()
    {
        BackColor = Tema.C("cabecalho");
        foreach (var l in new[] { Status, Conta, Versao }) { l.ForeColor = Tema.TextoSobreCabecalhoSuave; l.BackColor = BackColor; l.Font = Tema.Secundario; }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = (IntPtr)JanelaPadrao.HTTRANSPARENT; return; }
        base.WndProc(ref m);
    }
}

/// <summary>Menu lateral de seções: 232 px, itens de 40, ícones de 20; item ativo com fundo suave e texto na cor de ação.</summary>
public sealed class MenuLateral : Control, IControlePadrao
{
    private readonly List<(string Texto, Image? Icone)> _itens = new();
    private int _ativo, _sobre = -1;
    public event Action<int>? Escolhido;
    public int Quantidade => _itens.Count;

    public MenuLateral()
    {
        Dock = DockStyle.Left; Width = Padrao.Int("menu-lateral", "largura");
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public void Adicionar(string texto, Image? icone) { _itens.Add((texto, icone)); Invalidate(); }

    /// <summary>Marca o item e mostra a seção dele (como o clique).</summary>
    public void Selecionar(int i)
    {
        if (i < 0 || i >= _itens.Count || i == _ativo) return;
        _ativo = i; Invalidate(); Escolhido?.Invoke(i);
    }
    public void AplicarTema() => Invalidate();

    private Rectangle Item(int i)
    {
        int h = Padrao.Int("menu-lateral", "item-altura");
        return new Rectangle(12, 16 + i * (h + 4), Width - 24, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tema.C("superficie"));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = new Pen(Tema.C("borda"))) g.DrawLine(p, Width - 1, 0, Width - 1, Height);
        int tamIcone = Padrao.Int("menu-lateral", "icone");
        for (int i = 0; i < _itens.Count; i++)
        {
            var r = Item(i);
            if (i == _ativo || i == _sobre)
            {
                var cor = i == _ativo ? Tema.Misturar(Tema.C("acao"), Tema.C("superficie"), 0.88) : Tema.C("fundo");
                using var caminho = Tema.Retangulo(r, Tema.Marca.RaioControle);
                using var b = new SolidBrush(cor);
                g.FillPath(b, caminho);
            }
            int x = r.X + 12;
            if (_itens[i].Icone is { } ic) { g.DrawImage(ic, new Rectangle(x, r.Y + (r.Height - tamIcone) / 2, tamIcone, tamIcone)); x += tamIcone + 12; }
            TextRenderer.DrawText(g, _itens[i].Texto, Tema.Rotulo, new Rectangle(x, r.Y, r.Right - x, r.Height),
                i == _ativo ? Tema.C("acao") : i == _sobre ? Tema.C("texto") : Tema.C("texto-suave"),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    private int Indice(Point p) => Enumerable.Range(0, _itens.Count).FirstOrDefault(i => Item(i).Contains(p), -1);
    protected override void OnMouseMove(MouseEventArgs e) { var i = Indice(e.Location); Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; if (i != _sobre) { _sobre = i; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        var i = Indice(e.Location);
        if (e.Button == MouseButtons.Left && i >= 0 && i != _ativo) { _ativo = i; Invalidate(); Escolhido?.Invoke(i); }
        base.OnMouseDown(e);
    }
}
