using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace MarcaUi;

/// <summary>
/// Moldura de campo do padrão (36 px, raio da marca, borda 1 px; foco = borda 2 px na cor de ação) em volta de um
/// TextBox ou ComboBox sem borda. O <see cref="Formulario"/> já coloca a moldura sozinho.
/// <code>var pasta = new Campo(new TextBox()); pasta.Controle.Text = …</code>
/// </summary>
public sealed class Campo : Panel, IControlePadrao
{
    public Control Controle { get; }
    bool IControlePadrao.AplicaNosFilhos => false;

    public Campo(Control controle)
    {
        Controle = controle;
        Height = Padrao.Int("controles", "altura");
        Margin = Padding.Empty;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        controle.Margin = Padding.Empty;
        controle.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        switch (controle)
        {
            case TextBox tb: tb.BorderStyle = BorderStyle.None; tb.Multiline = false; break;
            case ComboBox cb:
                cb.FlatStyle = FlatStyle.Flat;
                cb.DrawMode = DrawMode.OwnerDrawFixed;
                cb.DrawItem += DesenharItem;
                PintorDeLista.Anexar(cb);
                break;
        }
        Controls.Add(controle);
        controle.GotFocus += (_, _) => Invalidate();
        controle.LostFocus += (_, _) => Invalidate();
        Click += (_, _) => controle.Focus();
        AplicarTema();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int dentro = 10;
        if (Controle is ComboBox cb)
        {
            cb.ItemHeight = Math.Max(16, Height - 8);
            cb.SetBounds(3, (Height - cb.Height) / 2, Width - 6, cb.Height);
        }
        else Controle.SetBounds(dentro, (Height - Controle.Height) / 2, Width - 2 * dentro, Controle.Height);
    }

    public void AplicarTema()
    {
        BackColor = Tema.C("superficie");
        Controle.BackColor = Tema.C("superficie");
        Controle.ForeColor = Tema.C("texto");
        Controle.Font = Tema.Corpo;
        Invalidate();
        Controle.Invalidate();
        PerformLayout();
    }

    private void DesenharItem(object? s, DrawItemEventArgs e)
    {
        if (s is not ComboBox cb || e.Index < 0) { e.DrawBackground(); return; }
        bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        var fundo = sel ? Tema.Misturar(Tema.C("acao"), Tema.C("superficie"), 0.85) : Tema.C("superficie");
        using (var b = new SolidBrush(fundo)) e.Graphics.FillRectangle(b, e.Bounds);
        var r = new Rectangle(e.Bounds.X + 7, e.Bounds.Y, e.Bounds.Width - 7, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), Tema.Corpo, r, Tema.C("texto"),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Tema.C("superficie"));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool foco = Controle.ContainsFocus;
        var r = new RectangleF(foco ? 1f : 0.5f, foco ? 1f : 0.5f, Width - (foco ? 2f : 1f), Height - (foco ? 2f : 1f));
        using var caminho = Tema.Retangulo(Rectangle.Round(r), Tema.Marca.RaioControle);
        using (var b = new SolidBrush(Enabled ? Tema.C("superficie") : Tema.C("fundo"))) g.FillPath(b, caminho);
        using var p = new Pen(foco ? Tema.C("acao") : Tema.C("borda-campo"), foco ? 2f : 1f);
        g.DrawPath(p, caminho);
    }

    /// <summary>Apaga a borda do ComboBox e desenha a seta do padrão.</summary>
    private sealed class PintorDeLista : NativeWindow
    {
        private static readonly ConditionalWeakTable<ComboBox, PintorDeLista> Anexados = new();
        private readonly ComboBox _cb;

        private PintorDeLista(ComboBox cb)
        {
            _cb = cb;
            if (cb.IsHandleCreated) AssignHandle(cb.Handle);
            cb.HandleCreated += (_, _) => AssignHandle(cb.Handle);
            cb.HandleDestroyed += (_, _) => ReleaseHandle();
        }

        public static void Anexar(ComboBox cb) { if (!Anexados.TryGetValue(cb, out _)) Anexados.Add(cb, new PintorDeLista(cb)); }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x000F) return; // WM_PAINT
            try
            {
                using var g = Graphics.FromHwnd(Handle);
                using (var p = new Pen(Tema.C("superficie"), 2)) g.DrawRectangle(p, 0, 0, _cb.Width - 1, _cb.Height - 1);
                int w = SystemInformation.VerticalScrollBarWidth + 4;
                var r = new Rectangle(_cb.Width - w, 1, w - 1, _cb.Height - 2);
                using (var b = new SolidBrush(Tema.C("superficie"))) g.FillRectangle(b, r);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                using var seta = new Pen(Tema.C("texto-suave"), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(seta, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
            }
            catch { }
        }
    }
}

/// <summary>
/// Pinta os botões no padrão (raio da marca, borda 1 px, texto 13/600, estados de passar o mouse e apertar),
/// por cima da pintura do Windows. Chamado pelo <see cref="Tema.AplicarBotao"/>.
/// </summary>
internal static class PintorDeBotao
{
    private sealed class Estado { public bool Sobre, Apertado; }
    private static readonly ConditionalWeakTable<Button, Estado> Estados = new();

    public static void Anexar(Button b)
    {
        if (Estados.TryGetValue(b, out _)) { b.Invalidate(); return; }
        var e = new Estado();
        Estados.Add(b, e);
        b.MouseEnter += (_, _) => { e.Sobre = true; b.Invalidate(); };
        b.MouseLeave += (_, _) => { e.Sobre = false; e.Apertado = false; b.Invalidate(); };
        b.MouseDown += (_, _) => { e.Apertado = true; b.Invalidate(); };
        b.MouseUp += (_, _) => { e.Apertado = false; b.Invalidate(); };
        b.GotFocus += (_, _) => b.Invalidate();
        b.LostFocus += (_, _) => b.Invalidate();
        b.Paint += (_, a) => Pintar(b, e, a.Graphics);
    }

    private static Color FundoAtras(Control c) => c.Parent is Cartao || c.Parent?.BackColor.A == 0 ? Tema.C("superficie") : c.Parent?.BackColor ?? Tema.C("fundo");

    private static void Pintar(Button b, Estado e, Graphics g)
    {
        var tag = b.Tag as string;
        var atras = tag == "link" ? b.BackColor : FundoAtras(b);
        g.Clear(atras);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fundo, texto, borda;
        switch (tag)
        {
            case "primario": fundo = e.Sobre ? Tema.C("acao-hover") : Tema.C("acao"); texto = Color.White; borda = fundo; break;
            case "perigo": fundo = e.Sobre ? ControlPaint.Dark(Tema.C("erro"), 0.05f) : Tema.C("erro"); texto = Color.White; borda = fundo; break;
            case "link": fundo = atras; texto = Tema.C("acao"); borda = atras; break;
            default:
                fundo = e.Apertado ? Tema.C("fundo") : Tema.C("superficie");
                texto = e.Sobre ? Tema.C("acao") : Tema.C("texto");
                borda = e.Sobre ? Tema.C("acao") : Tema.C("borda-campo");
                break;
        }
        if (!b.Enabled)
        {
            texto = Tema.Misturar(texto, fundo, 0.55);
            if (tag is "primario" or "perigo") { fundo = Tema.Misturar(fundo, atras, 0.55); borda = fundo; texto = Color.White; }
            else borda = Tema.Misturar(borda, fundo, 0.45);
        }
        if (e.Apertado && tag is "primario" or "perigo") fundo = Tema.Misturar(fundo, Color.Black, 0.12);
        var r = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
        using (var caminho = Tema.Retangulo(r, Tema.Marca.RaioControle))
        {
            using (var br = new SolidBrush(fundo)) g.FillPath(br, caminho);
            if (tag != "link") using (var p = new Pen(borda)) g.DrawPath(p, caminho);
        }
        if (b.Focused && tag != "link")
        {
            using var caminhoFoco = Tema.Retangulo(new Rectangle(1, 1, b.Width - 3, b.Height - 3), Tema.Marca.RaioControle);
            using var pf = new Pen(Tema.C("destaque"), 2f);
            g.DrawPath(pf, caminhoFoco);
        }
        using var sublinhado = tag == "link" && e.Sobre ? new Font(Tema.Corpo, FontStyle.Underline) : null;
        var fonte = sublinhado ?? (tag == "link" ? Tema.Corpo : Tema.Rotulo);
        TextRenderer.DrawText(g, b.Text, fonte, r, texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
}
