using MarcaUi.Licenca;

namespace MarcaUi;

/// <summary>
/// Painel que cobre o menu e as páginas enquanto a licença não está ativa (só na versão Nexotool).
/// Fluxo: licença salva (confere e revalida no site) → senão e-mail e chave do site → ativada.
/// Some sozinho quando a licença fica ativa; volta se o site a cancelar.
/// Mesmo fluxo e textos do painel WPF (MarcaUi.Wpf/Tela/Licenca.cs) e do Python (marca_ui/janela.py).
/// </summary>
internal sealed class PainelLicenca : Panel, IControlePadrao
{
    public LicencaSite Guarda { get; }
    private readonly JanelaPadrao _janela;
    private readonly string _programa;
    private readonly CartaoLicenca _cartao = new();
    private readonly Label _titulo = new() { Tag = "tituloDialogo", AutoSize = true };
    private readonly Label _texto = new() { AutoSize = true };
    private readonly TextBox _email = new() { PlaceholderText = "e-mail da sua conta no site" };
    private readonly TextBox _chave = new() { PlaceholderText = "WIN-XXXX-XXXX-XXXX-XXXX", CharacterCasing = CharacterCasing.Upper };
    private readonly Formulario _form = new();
    private readonly Label _situacao = new() { Tag = "secundario", AutoSize = true };
    private readonly Button _principal = new() { Tag = "primario", AutoSize = true, Dock = DockStyle.Right };
    private Action? _acao;
    private bool _mostraForm, _mostraSituacao;

    public PainelLicenca(JanelaPadrao janela, string produtoId, string programa)
    {
        _janela = janela; _programa = programa;
        Guarda = Licenciamento.Criar(produtoId, programa);
        Dock = DockStyle.Fill;
        DoubleBuffered = true;

        int pad = Padrao.Int("dialogo", "padding");
        _cartao.Padding = new Padding(pad);
        _cartao.DefinirLargura(Padrao.Int("dialogo", "largura") + 80);

        _form.Linha("E-mail", _email);
        _form.Linha("Chave", _chave);

        var link = new Button { Text = "Obter licença no site", Tag = "link", AutoSize = true, Margin = Padding.Empty };
        var conta = new Button { Text = "Ver minha chave", Tag = "link", AutoSize = true, Margin = new Padding(Padrao.Int("controles", "entre-botoes"), 0, 0, 0) };
        var esquerda = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, Margin = Padding.Empty, Padding = Padding.Empty };
        esquerda.Controls.Add(link);
        esquerda.Controls.Add(conta);
        var botoes = new Panel { Height = Padrao.Int("controles", "altura"), Margin = Padding.Empty };
        botoes.Controls.Add(esquerda);
        botoes.Controls.Add(_principal);

        _cartao.Titulo_ = _titulo; _cartao.Form = _form; _cartao.Botoes = botoes;
        // Control.Visible é falso enquanto a janela não aparece: os espaços usam o que o painel pediu
        _cartao.Visivel = c => c == _form ? _mostraForm : c == _situacao ? _mostraSituacao : true;
        _cartao.Controls.Add(_titulo);
        _cartao.Controls.Add(_texto);
        _cartao.Controls.Add(_form);
        _cartao.Controls.Add(_situacao);
        _cartao.Controls.Add(botoes);
        Controls.Add(_cartao);
        Resize += (_, _) => Centralizar();
        _cartao.SizeChanged += (_, _) => Centralizar();

        _principal.Click += (_, _) => _acao?.Invoke();
        _email.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _chave.Focus(); } };
        _chave.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _acao?.Invoke(); } };
        link.Click += (_, _) => Licenciamento.AbrirNoNavegador(Licenciamento.PaginaDoProduto(produtoId));
        conta.Click += (_, _) => Licenciamento.AbrirNoNavegador(Licenciamento.PaginaDaConta);

        Guarda.Mudou += st => { if (IsHandleCreated) BeginInvoke(() => Mostrar(st)); };
        Ocupado("Conferindo a licença…");
        janela.Shown += async (_, _) => Mostrar(await Guarda.RetomarAsync());
    }

    public void AplicarTema() => BackColor = Tema.C("fundo");

    private void Centralizar()
    {
        _cartao.Location = new Point(Math.Max(0, (ClientSize.Width - _cartao.Width) / 2), Math.Max(0, (ClientSize.Height - _cartao.Height) / 2));
    }

    private void Estado(string titulo, string texto, string? principal = null, Action? acao = null, bool formulario = false)
    {
        _titulo.Text = titulo;
        _texto.Text = texto;
        _principal.Text = principal ?? ""; _acao = acao;
        _principal.Visible = principal is not null;
        _principal.Enabled = true;
        _mostraForm = formulario;
        _form.Visible = formulario;
        Aviso("");
    }

    /// <summary>Linha de situação; vazia, some junto com o espaço antes dela.</summary>
    private void Aviso(string texto)
    {
        _situacao.Text = texto;
        _mostraSituacao = texto.Length > 0;
        _situacao.Visible = _mostraSituacao;
        _cartao.PerformLayout();
    }

    private void Ocupado(string texto)
    {
        Estado($"{_programa} · licença Nexotool", texto);
        Visible = true;
    }

    private void Mostrar(SituacaoLicenca st)
    {
        var conta = _janela.Rodape.Conta;
        switch (st.Estado)
        {
            case EstadoLicenca.Autorizado:
                conta.Text = Guarda.Email is { } email ? $"Licença ativa · {email}" : "Licença ativa";
                Visible = false;
                return;
            case EstadoLicenca.SemComunicacao:
                conta.Text = "Sem comunicação";
                Estado("Sem comunicação com o site", st.Mensagem, "Tentar de novo", () => _ = Retomar());
                break;
            default:
                conta.Text = "Sem licença";
                Estado("Ative a sua licença",
                    $"Informe o e-mail da sua conta no site Nexotool e a chave do {_programa}. " +
                    "A chave aparece em Minha conta, no site, depois que a licença é liberada com o cupom.",
                    "Ativar", () => _ = Ativar(), formulario: true);
                if (st.Codigo is not null) Aviso(st.Mensagem);
                break;
        }
        Visible = true;
        if (_mostraForm) BeginInvoke(() => (_email.Text.Length > 0 ? _chave : _email).Focus());
    }

    private async Task Retomar()
    {
        Ocupado("Conferindo a licença…");
        Mostrar(await Guarda.RetomarAsync(revalidarEmFundo: false));
    }

    private async Task Ativar()
    {
        _principal.Enabled = false;
        Aviso("Ativando…");
        Mostrar(await Guarda.AtivarAsync(_email.Text, _chave.Text));
    }

    /// <summary>Espaços iguais aos do painel WPF e do Python: título → texto 8, antes do formulário 16, antes dos botões 20, demais 12.</summary>
    private sealed class CartaoLicenca : Cartao
    {
        public Control? Titulo_, Form, Botoes;
        public Func<Control, bool> Visivel = _ => true;

        protected override int Espaco(Control c)
        {
            if (c == Titulo_) return 8;
            Control? proximo = null;
            for (int i = Controls.GetChildIndex(c) + 1; i < Controls.Count; i++)
                if (Visivel(Controls[i])) { proximo = Controls[i]; break; }
            // o formulário já termina com o espaço entre linhas (12)
            int ja = c == Form ? Padrao.Int("formulario", "entre-linhas") : 0;
            return Math.Max(0, (proximo == Botoes ? 20 : proximo == Form ? 16 : 12) - ja);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            // a visibilidade muda os espaços: recalcula as margens antes de posicionar
            foreach (Control c in Controls) c.Margin = new Padding(0, 0, 0, Controls.GetChildIndex(c) == Controls.Count - 1 ? 0 : Espaco(c));
            base.OnLayout(e);
        }
    }
}
