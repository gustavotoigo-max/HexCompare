using MarcaUi;

namespace HexCompare;

internal static class Program
{
    /// <summary>Repositório público dos instaladores da versão Datarestore (releases vX.Y.Z com HexCompare-Setup.exe).</summary>
    internal const string RepositorioDatarestore = "gustavotoigo-max/HexCompare";

    /// <summary>Id do produto no site Nexotool (lib/products.js e npap.product).</summary>
    internal const string Produto = "hexcompare";

    /// <summary>
    /// "--captura arquivo.png [claro|escuro] [demo]" salva a imagem da janela e fecha (usado no CI para conferir as duas marcas).
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Tema.Iniciar("HexCompare");
        if (args.Contains("claro")) Tema.Definir(Tema.Modo.Claro);
        if (args.Contains("escuro")) Tema.Definir(Tema.Modo.Escuro);
        var janela = new MainForm();
        int i = Array.IndexOf(args, "--captura");
        if (i >= 0 && i + 1 < args.Length)
        {
            if (args.Contains("demo")) Captura.Demonstrar(janela);
            Captura.Preparar(janela, args[i + 1]);
        }
        else
        {
            janela.ExigirLicenca(Produto); // só na versão Nexotool: conta do site com licença ativa (cupom)
        }
        Application.Run(janela);
    }
}

internal static class Captura
{
    /// <summary>"demo": compara dois arquivos de exemplo ao abrir, para a captura mostrar a lista de diferenças.</summary>
    public static void Demonstrar(MainForm janela)
    {
        var pasta = Path.Combine(Path.GetTempPath(), "hexcompare-demo");
        Directory.CreateDirectory(pasta);
        var a = new byte[64 * 1024];
        new Random(7).NextBytes(a);
        var b = (byte[])a.Clone();
        foreach (int k in new[] { 16, 17, 18, 1024, 2048, 2049, 9000, 30000, 30001, 30002, 30003, 50000 }) b[k] ^= 0x5A;
        string pa = Path.Combine(pasta, "cadastro-original.dat"), pb = Path.Combine(pasta, "cadastro-recuperado.dat");
        File.WriteAllBytes(pa, a); File.WriteAllBytes(pb, b);
        janela.Shown += async (_, _) =>
        {
            janela.ArquivoA.SetFile(pa); janela.ArquivoB.SetFile(pb);
            await janela.CompareAsync();
        };
    }

    /// <summary>Espera o layout e a pintura, copia da tela só a área do programa e fecha.</summary>
    public static void Preparar(Form janela, string arquivo)
    {
        janela.StartPosition = FormStartPosition.Manual;
        janela.Location = Point.Empty;
        janela.Shown += (_, _) =>
        {
            var t = new System.Windows.Forms.Timer { Interval = 1500 };
            t.Tick += (_, _) =>
            {
                t.Dispose();
                using var bmp = new Bitmap(janela.ClientSize.Width, janela.ClientSize.Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(janela.PointToScreen(Point.Empty), Point.Empty, janela.ClientSize);
                bmp.Save(arquivo);
                janela.Close();
            };
            t.Start();
        };
    }
}
