using MarcaUi;

namespace HexCompare;

internal static class Program
{
    /// <summary>Repositório público dos instaladores da versão Datarestore (releases vX.Y.Z com HexCompare-Setup.exe).</summary>
    internal const string RepositorioDatarestore = "gustavotoigo-max/HexCompare";

    /// <summary>
    /// "--captura arquivo.png [claro|escuro]" salva a imagem da janela e fecha (usado no CI para conferir as duas marcas).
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
        if (i >= 0 && i + 1 < args.Length) Captura.Preparar(janela, args[i + 1]);
        Application.Run(janela);
    }
}

internal static class Captura
{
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
