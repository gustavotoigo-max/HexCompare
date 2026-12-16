using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace MarcaUi;

/// <summary>
/// Tema WinForms do padrão de janela. Cores, fontes e raios vêm de <see cref="Padrao"/> (marca da compilação).
/// Tema claro, escuro ou automático (segue o Windows); a escolha fica em %LOCALAPPDATA%\&lt;programa&gt;\tema.txt.
///
/// Marque os controles pelo Tag para o papel no padrão:
/// botões "primario", "perigo", "link"; rótulos "tituloPagina", "subtitulo", "rotuloSecao", "secundario", "dica", "mono";
/// caixa de texto "log". Os demais controles já saem no padrão.
/// </summary>
public static class Tema
{
    public enum Modo { Automatico, Claro, Escuro }

    public static Marca Marca { get; private set; } = Padrao.Carregar(false);
    public static Modo Escolha { get; private set; } = Modo.Automatico;
    public static event Action? Mudou;

    private static string _programa = "MarcaUi";
    private static string Arquivo => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), _programa, "tema.txt");

    public static Color C(string nome) => Marca[nome];
    public static Color Branco => Color.White;
    public static Color TextoSobreCabecalho => Color.FromArgb(0xF8, 0xFA, 0xFC);
    public static Color TextoSobreCabecalhoSuave => Color.FromArgb(0xCB, 0xD5, 0xE1);

    /// <summary>Chame uma vez no Program.Main, antes de criar janelas.</summary>
    public static void Iniciar(string programa)
    {
        _programa = programa;
        CarregarFontes();
        try
        {
            if (File.Exists(Arquivo))
                Escolha = File.ReadAllText(Arquivo).Trim() switch { "claro" => Modo.Claro, "escuro" => Modo.Escuro, _ => Modo.Automatico };
        }
        catch { }
        Marca = Padrao.Carregar(EscuroAgora());
    }

    /// <param name="aplicar">false: só troca as cores (o programa reaplica nos seus controles; usado por quem tem tema próprio).</param>
    public static void Definir(Modo modo, bool aplicar = true)
    {
        Escolha = modo;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
            File.WriteAllText(Arquivo, modo switch { Modo.Claro => "claro", Modo.Escuro => "escuro", _ => "automatico" });
        }
        catch { }
        Marca = Padrao.Carregar(EscuroAgora());
        if (aplicar) foreach (Form f in Application.OpenForms) Aplicar(f);
        Mudou?.Invoke();
    }

    private static bool EscuroAgora() => Escolha switch
    {
        Modo.Claro => false,
        Modo.Escuro => true,
        _ => SistemaEscuro(),
    };

    public static bool SistemaEscuro()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------ fontes
    private static readonly PrivateFontCollection Privadas = new();
    [DllImport("gdi32.dll")] private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

    /// <summary>Fontes da marca embutidas (Datarestore: IBM Plex e Montserrat). GDI+ e GDI passam a enxergá-las.</summary>
    private static void CarregarFontes()
    {
        var asm = typeof(Tema).Assembly;
        foreach (var nome in asm.GetManifestResourceNames().Where(n => n.StartsWith("MarcaUi.fontes.", StringComparison.Ordinal)))
        {
            using var s = asm.GetManifestResourceStream(nome)!;
            var dados = new byte[s.Length];
            s.ReadExactly(dados);
            var ptr = Marshal.AllocCoTaskMem(dados.Length); // fica alocado enquanto o programa roda
            Marshal.Copy(dados, 0, ptr, dados.Length);
            Privadas.AddMemoryFont(ptr, dados.Length);
            uint qtd = 0;
            try { AddFontMemResourceEx(ptr, (uint)dados.Length, IntPtr.Zero, ref qtd); } catch { }
        }
    }

    private static FontFamily Familia(string nome)
    {
        foreach (var f in Privadas.Families) if (f.Name == nome) return f;
        try { return new FontFamily(nome); } catch { }
        try { return new FontFamily("Segoe UI"); } catch { return FontFamily.GenericSansSerif; }
    }

    private static readonly Dictionary<(string, float, FontStyle), Font> Cache = new();

    /// <summary>Fonte em pixels do padrão (o WinForms usa pontos: px × 0,75).</summary>
    private static Font F(string familia, double px, bool semibold)
    {
        var chave = (familia + (semibold ? "|600" : ""), (float)px, FontStyle.Regular);
        if (Cache.TryGetValue(chave, out var f)) return f;
        var fam = Familia(familia);
        // "Semibold": nas fontes da Datarestore é outra família (IBM Plex Sans SemiBold); na Segoe é "Segoe UI Semibold"
        if (semibold)
        {
            var nomeSemi = familia.StartsWith("Segoe", StringComparison.Ordinal) ? "Segoe UI Semibold" : familia + " SemiBold";
            var semi = Familia(nomeSemi);
            f = semi.Name == nomeSemi ? new Font(semi, (float)(px * 0.75), FontStyle.Regular) : new Font(fam, (float)(px * 0.75), FontStyle.Bold);
        }
        else f = new Font(fam, (float)(px * 0.75), FontStyle.Regular);
        Cache[chave] = f;
        return f;
    }

    private static double Px(string papel) => Padrao.Item(0, "texto", papel);

    public static Font Corpo => F(Marca.FonteInterface, Px("corpo"), false);
    public static Font Rotulo => F(Marca.FonteInterface, Px("rotulo-e-botao"), true);
    public static Font Subtitulo => F(Marca.FonteInterface, Px("subtitulo"), false);
    public static Font Tabela => F(Marca.FonteInterface, Px("tabela"), false);
    public static Font Secundario => F(Marca.FonteInterface, Px("secundario"), false);
    public static Font Dica => F(Marca.FonteInterface, Px("dica"), false);
    public static Font RotuloSecao => F(Marca.FonteInterface, Px("rotulo-secao"), true);
    public static Font TituloPagina => F(Marca.FonteTitulos, Px("titulo-pagina"), true);
    public static Font TituloDialogo => F(Marca.FonteTitulos, Px("titulo-dialogo"), true);
    public static Font Mono => F(Marca.FonteMono, Padrao.Num("log", "tamanho"), false);
    /// <summary>Código de login em destaque (painel de licença).</summary>
    public static Font Codigo => F(Marca.FonteMono, 26, true);

    // ------------------------------------------------------------------ aplicar
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hwnd, string? app, string? idList);

    /// <summary>Aplica o tema a um controle e a todos os filhos (chame no fim do construtor da janela).</summary>
    public static void Aplicar(Control c)
    {
        var tag = c.Tag as string;
        switch (c)
        {
            case IControlePadrao p:
                p.AplicarTema();
                if (!p.AplicaNosFilhos) return;
                break;
            case Form f:
                f.BackColor = C("fundo"); f.ForeColor = C("texto"); f.Font = Corpo;
                break;
            case TextBoxBase tb when tag == "log":
                tb.BackColor = C("cabecalho"); tb.ForeColor = Color.FromArgb(0xE6, 0xEC, 0xF5); tb.Font = Mono;
                tb.BorderStyle = BorderStyle.None;
                Rolagem(tb);
                break;
            case TextBoxBase tb:
                tb.BackColor = C("superficie"); tb.ForeColor = C("texto"); tb.Font = Corpo;
                tb.BorderStyle = tb.Multiline ? BorderStyle.None : BorderStyle.FixedSingle;
                Rolagem(tb);
                break;
            case ListView lv:
                lv.BackColor = C("superficie"); lv.ForeColor = C("texto"); lv.Font = Tabela; lv.BorderStyle = BorderStyle.None;
                Rolagem(lv);
                break;
            case TreeView tv:
                tv.BackColor = C("superficie"); tv.ForeColor = C("texto"); tv.Font = Corpo; tv.BorderStyle = BorderStyle.None;
                Rolagem(tv);
                break;
            case DataGridView g:
                AplicarGrade(g);
                break;
            case ComboBox cb:
                cb.BackColor = C("superficie"); cb.ForeColor = C("texto"); cb.Font = Corpo; cb.FlatStyle = FlatStyle.Flat;
                break;
            case Button b:
                AplicarBotao(b);
                break;
            case CheckBox or RadioButton:
                c.BackColor = Color.Transparent; c.ForeColor = C("texto"); c.Font = Corpo;
                break;
            case LinkLabel ll:
                ll.LinkColor = ll.ActiveLinkColor = ll.VisitedLinkColor = C("acao"); ll.BackColor = Color.Transparent; ll.Font = Corpo;
                break;
            case Label l:
                l.BackColor = Color.Transparent;
                (l.Font, l.ForeColor) = tag switch
                {
                    "tituloPagina" => (TituloPagina, C("texto")),
                    "tituloDialogo" => (TituloDialogo, C("texto")),
                    "subtitulo" => (Subtitulo, C("texto-suave")),
                    "rotuloSecao" => (RotuloSecao, C("texto-suave")),
                    "secundario" => (Secundario, C("texto-suave")),
                    "dica" => (Dica, C("texto-suave")),
                    "mono" => (Mono, C("texto")),
                    "rotulo" => (Rotulo, C("texto")),
                    _ => (Corpo, C("texto")),
                };
                break;
            case Panel p when tag == "transparente":
                p.BackColor = Color.Transparent;
                break;
            case Panel or TableLayoutPanel or FlowLayoutPanel or SplitContainer or TabPage or UserControl:
                c.BackColor = DentroDeCartao(c) ? C("superficie") : C("fundo");
                c.ForeColor = C("texto");
                break;
        }
        foreach (Control filho in c.Controls) Aplicar(filho);
    }

    private static bool DentroDeCartao(Control c)
    {
        for (var p = c.Parent; p != null; p = p.Parent) if (p is Cartao) return true;
        return false;
    }

    public static void AplicarBotao(Button b)
    {
        var tag = b.Tag as string;
        b.FlatStyle = FlatStyle.Flat;
        b.UseVisualStyleBackColor = false;
        b.Cursor = Cursors.Hand;
        b.Font = tag == "link" ? Corpo : Rotulo;
        b.Height = Padrao.Int("controles", "altura");
        if (b.AutoSize) b.MinimumSize = new Size(Padrao.Int("controles", "botao-largura-minima"), b.Height);
        else if (b.Width < Padrao.Int("controles", "botao-largura-minima") && tag != "link") b.Width = Padrao.Int("controles", "botao-largura-minima");
        b.FlatAppearance.BorderSize = tag == "link" ? 0 : 1;
        Color fundo, texto, borda, hover;
        switch (tag)
        {
            case "primario": fundo = C("acao"); texto = Branco; borda = C("acao"); hover = C("acao-hover"); break;
            case "perigo": fundo = C("erro"); texto = Branco; borda = C("erro"); hover = ControlPaint.Dark(C("erro"), 0.05f); break;
            case "link": fundo = DentroDeCartao(b) ? C("superficie") : b.Parent?.BackColor ?? C("fundo"); texto = C("acao"); borda = fundo; hover = fundo; break;
            default: fundo = C("superficie"); texto = C("texto"); borda = C("borda-campo"); hover = C("fundo"); break;
        }
        if (!b.Enabled) { texto = Misturar(texto, fundo, 0.45); borda = Misturar(borda, fundo, 0.45); }
        b.BackColor = fundo; b.ForeColor = texto; b.FlatAppearance.BorderColor = borda;
        b.FlatAppearance.MouseOverBackColor = hover;
        b.FlatAppearance.MouseDownBackColor = hover;
        b.EnabledChanged -= AoHabilitar;
        b.EnabledChanged += AoHabilitar;
        PintorDeBotao.Anexar(b); // cantos arredondados, borda e estados desenhados pelo padrão
    }

    private static void AoHabilitar(object? s, EventArgs e) { if (s is Button b) AplicarBotao(b); }

    public static void AplicarGrade(DataGridView g)
    {
        g.BackgroundColor = C("superficie"); g.GridColor = C("borda"); g.BorderStyle = BorderStyle.None;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = Padrao.Int("tabela", "cabecalho");
        g.RowTemplate.Height = Padrao.Int("tabela", "linha");
        g.ColumnHeadersDefaultCellStyle.BackColor = C("superficie");
        g.ColumnHeadersDefaultCellStyle.ForeColor = C("texto-suave");
        // cabeçalho não muda de cor com a célula selecionada
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = C("superficie");
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor = C("texto-suave");
        g.ColumnHeadersDefaultCellStyle.Font = Secundario;
        g.DefaultCellStyle.BackColor = C("superficie");
        g.DefaultCellStyle.ForeColor = C("texto");
        g.DefaultCellStyle.Font = Tabela;
        g.DefaultCellStyle.SelectionBackColor = Misturar(C("acao"), C("superficie"), 0.82);
        g.DefaultCellStyle.SelectionForeColor = C("texto");
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.RowHeadersVisible = false;
        Rolagem(g);
    }

    /// <summary>Mistura a com b (t=0 só a, t=1 só b).</summary>
    public static Color Misturar(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    public static GraphicsPath Retangulo(Rectangle r, int raio)
    {
        var p = new GraphicsPath();
        int d = Math.Min(raio * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> Arredondados = new();

    /// <summary>Recorta o controle com cantos arredondados (botões).</summary>
    public static void Arredondar(Control c, int raio)
    {
        void Fazer()
        {
            if (c.Width <= 0 || c.Height <= 0) return;
            using var p = Retangulo(new Rectangle(0, 0, c.Width, c.Height), raio);
            c.Region = new Region(p);
        }
        if (Arredondados.TryAdd(c, true)) c.SizeChanged += (_, _) => Fazer();
        Fazer();
    }

    private static void Rolagem(Control c)
    {
        void Fazer() { try { SetWindowTheme(c.Handle, Marca.Escuro ? "DarkMode_Explorer" : "Explorer", null); } catch { } }
        if (c.IsHandleCreated) Fazer(); else c.HandleCreated += (_, _) => Fazer();
    }
}

/// <summary>Controles do padrão que se pintam sozinhos com as cores do <see cref="Tema"/>.</summary>
public interface IControlePadrao
{
    void AplicarTema();

    /// <summary>False quando o próprio controle cuida das cores dos filhos (cabeçalho, faixa, rodapé).</summary>
    bool AplicaNosFilhos => true;
}
