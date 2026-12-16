using System.Drawing.Drawing2D;
using MarcaUi.Licenca;

namespace MarcaUi;

/// <summary>
/// Painel que cobre o menu e as páginas enquanto a licença não está liberada (só na versão Nexotool).
/// Fluxo: retoma o acesso salvo → senão "Entrar pelo navegador" (código conferido no site) → sessão aberta.
/// Some sozinho quando a licença fica ativa; volta se ela for revogada ou a conta for usada em outro computador.
/// Mesmo fluxo e textos do painel WPF (MarcaUi.Wpf/Tela/Licenca.cs).
/// </summary>
internal sealed class PainelLicenca : Panel, IControlePadrao
{
    public LicenseGuard Guarda { get; }
    private readonly JanelaPadrao _janela;
    private readonly string _programa;
    private readonly CartaoLicenca _cartao = new();
    private readonly Label _titulo = new() { Tag = "tituloDialogo", AutoSize = true };
    private readonly Label _texto = new() { AutoSize = true };
    private readonly CaixaCodigo _caixaCodigo = new() { Visible = false };
    private readonly Label _situacao = new() { Tag = "secundario", AutoSize = true };
    private readonly Button _principal = new() { Tag = "primario", AutoSize = true };
    private readonly Button _secundario = new() { AutoSize = true };
    private readonly Button _link = new() { Text = "Obter licença no site", Tag = "link", AutoSize = true, Dock = DockStyle.Left };
    private DeviceCodeInfo? _pedido;
    private CancellationTokenSource? _espera;
    private Action? _acaoPrincipal, _acaoSecundaria;
    private bool _mostraCodigo, _mostraSituacao;

    public PainelLicenca(JanelaPadrao janela, string produtoId, string programa)
    {
        _janela = janela; _programa = programa;
        Guarda = Licenciamento.Criar(produtoId, programa);
        Dock = DockStyle.Fill;
        DoubleBuffered = true;

        int pad = Padrao.Int("dialogo", "padding");
        _cartao.Padding = new Padding(pad);
        _cartao.DefinirLargura(Padrao.Int("dialogo", "largura") + 80);

        var direita = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty, Padding = Padding.Empty };
        _principal.Margin = new Padding(Padrao.Int("controles", "entre-botoes"), 0, 0, 0);
        _secundario.Margin = Padding.Empty;
        direita.Controls.Add(_principal);
        direita.Controls.Add(_secundario);
        var botoes = new Panel { Height = Padrao.Int("controles", "altura"), Margin = Padding.Empty };
        _cartao.Titulo_ = _titulo; _cartao.Botoes = botoes; _cartao.Codigo = _caixaCodigo;
        // Control.Visible é falso enquanto a janela não aparece: os espaços usam o que o painel pediu
        _cartao.Visivel = c => c == _caixaCodigo ? _mostraCodigo : c == _situacao ? _mostraSituacao : true;
        botoes.Controls.Add(_link);
        botoes.Controls.Add(direita);

        _cartao.Controls.Add(_titulo);
        _cartao.Controls.Add(_texto);
        _cartao.Controls.Add(_caixaCodigo);
        _cartao.Controls.Add(_situacao);
        _cartao.Controls.Add(botoes);
        Controls.Add(_cartao);
        Resize += (_, _) => Centralizar();
        _cartao.SizeChanged += (_, _) => Centralizar();

        _principal.Click += (_, _) => _acaoPrincipal?.Invoke();
        _secundario.Click += (_, _) => _acaoSecundaria?.Invoke();
        _link.Click += (_, _) => Licenciamento.AbrirNoNavegador(Licenciamento.SiteConta);

        Guarda.StatusChanged += st => { if (IsHandleCreated) BeginInvoke(() => Mostrar(st)); };
        janela.FormClosed += (_, _) => { _espera?.Cancel(); try { Task.Run(Guarda.CloseAsync).Wait(TimeSpan.FromSeconds(4)); } catch { } };
        Conectando("Conferindo a licença…");
        janela.Shown += async (_, _) => Mostrar(await Guarda.ResumeAsync());
    }

    public void AplicarTema() => BackColor = Tema.C("fundo");

    private void Centralizar()
    {
        _cartao.Location = new Point(Math.Max(0, (ClientSize.Width - _cartao.Width) / 2), Math.Max(0, (ClientSize.Height - _cartao.Height) / 2));
    }

    private void Estado(string titulo, string texto, string? principal, Action? acaoPrincipal, string? secundario = null, Action? acaoSecundaria = null)
    {
        _titulo.Text = titulo;
        _texto.Text = texto;
        _principal.Text = principal ?? ""; _acaoPrincipal = acaoPrincipal;
        _principal.Visible = principal is not null;
        _secundario.Text = secundario ?? ""; _acaoSecundaria = acaoSecundaria;
        _secundario.Visible = secundario is not null;
        MostrarCodigo(false);
        Situacao("");
    }

    private void Situacao(string texto)
    {
        _situacao.Text = texto;
        _mostraSituacao = texto.Length > 0;
        _situacao.Visible = _mostraSituacao;
        _cartao.PerformLayout();
    }

    private void MostrarCodigo(bool sim)
    {
        _mostraCodigo = sim;
        _caixaCodigo.Visible = sim;
        _cartao.PerformLayout();
    }

    private void Conectando(string texto)
    {
        Estado($"{_programa} · conta Nexotool", texto, null, null);
        Visible = true;
    }

    private void Mostrar(GuardStatus st)
    {
        switch (st.State)
        {
            case GuardState.Authorized:
                Visible = false;
                _janela.Rodape.Conta.Text = "Licença ativa";
                return;
            case GuardState.Offline when Guarda.IsAuthorized:
                Visible = false;
                _janela.Rodape.Conta.Text = $"Sem comunicação · liberado por {Math.Ceiling(Guarda.AuthorizedFor.TotalMinutes):0} min";
                return;
            case GuardState.Offline:
                _janela.Rodape.Conta.Text = "Sem comunicação";
                Estado("Sem comunicação com o servidor", st.Message, "Tentar de novo", () => _ = Retomar());
                break;
            case GuardState.Conflict:
                _janela.Rodape.Conta.Text = "Conta em uso em outro computador";
                Estado("Conta em uso", st.Message, "Tentar de novo", () => _ = Retomar(), "Sair da conta", () => _ = Sair());
                break;
            case GuardState.Denied:
                _janela.Rodape.Conta.Text = "Sem licença";
                Estado("Licença não liberada", st.Message + " A licença é liberada pelo site Nexotool, com cupom.",
                    "Tentar de novo", () => _ = Retomar(), "Sair da conta", () => _ = Sair());
                break;
            default:
                if (_pedido != null && _espera != null) return; // aguardando a confirmação no site
                _janela.Rodape.Conta.Text = "Sem conta conectada";
                Estado("Entre com sua conta Nexotool",
                    $"O {_programa} precisa de uma licença ativa na sua conta do site Nexotool. O site abre no navegador e você confirma um código.",
                    "Entrar pelo navegador", () => _ = Entrar());
                if (st.Code is not null) Situacao(st.Message);
                break;
        }
        Visible = true;
    }

    private async Task Retomar()
    {
        Conectando("Conectando…");
        Mostrar(await Guarda.ResumeAsync());
    }

    private async Task Sair()
    {
        Conectando("Saindo da conta…");
        await Guarda.LogoutAsync();
    }

    private async Task Entrar()
    {
        Conectando("Pedindo o código ao servidor…");
        try { _pedido = await Guarda.BeginLoginAsync(); }
        catch (NpapException e)
        {
            Estado("Não foi possível começar", e.IsNetwork ? "Sem comunicação com o servidor. Verifique a internet." : e.Message,
                "Tentar de novo", () => _ = Entrar());
            return;
        }
        var pedido = _pedido;
        Estado("Confirme no navegador",
            "O site da Nexotool abriu no navegador. Entre na sua conta, confira se o código abaixo é o mesmo e clique em Autorizar.",
            "Abrir o site de novo", () => Licenciamento.AbrirNoNavegador(pedido.VerificationUriComplete),
            "Copiar código", () => { try { Clipboard.SetText(pedido.UserCode); Situacao("Código copiado."); } catch { } });
        _caixaCodigo.Text = pedido.UserCode;
        MostrarCodigo(true);
        Situacao("Aguardando a confirmação no site…");
        Licenciamento.AbrirNoNavegador(pedido.VerificationUriComplete);
        _espera = new CancellationTokenSource();
        GuardStatus st;
        try { st = await Guarda.CompleteLoginAsync(pedido, _espera.Token); }
        catch (OperationCanceledException) { return; }
        finally { _pedido = null; _espera?.Dispose(); _espera = null; }
        Mostrar(st);
    }

    /// <summary>Espaços iguais aos do painel WPF: título → texto 8, antes do código 16, antes dos botões 20, demais 12.</summary>
    private sealed class CartaoLicenca : Cartao
    {
        public Control? Titulo_, Botoes, Codigo;
        public Func<Control, bool> Visivel = _ => true;

        protected override int Espaco(Control c)
        {
            if (c == Titulo_) return 8;
            Control? proximo = null;
            for (int i = Controls.GetChildIndex(c) + 1; i < Controls.Count; i++)
                if (Visivel(Controls[i])) { proximo = Controls[i]; break; }
            return proximo == Botoes ? 20 : proximo == Codigo ? 16 : 12;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            // a visibilidade muda os espaços: recalcula as margens antes de posicionar
            foreach (Control c in Controls) c.Margin = new Padding(0, 0, 0, Controls.GetChildIndex(c) == Controls.Count - 1 ? 0 : Espaco(c));
            base.OnLayout(e);
        }
    }

    /// <summary>Código do login em destaque: fundo ação-suave, raio de controle, fonte mono 26/600.</summary>
    private sealed class CaixaCodigo : Control, IControlePadrao
    {
        public CaixaCodigo()
        {
            Height = 60;
            Margin = Padding.Empty;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void AplicarTema() => Invalidate();

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Tema.C("superficie"));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var caminho = Tema.Retangulo(new Rectangle(0, 0, Width - 1, Height - 1), Tema.Marca.RaioControle);
            var fundo = Tema.Misturar(Tema.C("acao"), Tema.C("superficie"), 0.88);
            using (var b = new SolidBrush(fundo)) g.FillPath(b, caminho);
            TextRenderer.DrawText(g, Text, Tema.Codigo, ClientRectangle, Tema.C("texto"),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
