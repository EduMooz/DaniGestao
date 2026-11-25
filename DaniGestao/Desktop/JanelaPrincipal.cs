using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace DaniGestao.Desktop;

/// <summary>
/// Janela do programa: mostra o sistema (que roda dentro do próprio programa, só neste computador)
/// num WebView2, o motor do Microsoft Edge. Sem navegador e sem barra de endereço.
/// Fechar a janela desliga o sistema.
/// </summary>
public class JanelaPrincipal : Form
{
    public const string NomePrograma = "Dani Gestão";
    internal static readonly Color Fundo = Color.FromArgb(0xF7, 0xF1, 0xF9); // lilás bem claro, igual ao sistema

    private readonly Uri endereco;
    private readonly WebView2 navegador = new() { Dock = DockStyle.Fill };

    /// <summary>Abre a janela e só volta quando ela for fechada (o WinForms precisa de uma thread STA).</summary>
    public static void Executar(string endereco)
    {
        var thread = new Thread(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new JanelaPrincipal(endereco));
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    /// <summary>Quando a Dani abre o programa duas vezes.</summary>
    public static void AvisarJaAberto() =>
        MessageBox.Show("O Dani Gestão já está aberto. Procure a janela dele na barra de tarefas.",
                        NomePrograma, MessageBoxButtons.OK, MessageBoxIcon.Information);

    private JanelaPrincipal(string endereco)
    {
        this.endereco = new Uri(endereco);
        Text = NomePrograma;
        Icon = Visual.IconeDoPrograma();
        BackColor = Fundo;
        MinimumSize = new Size(1000, 650);
        Size = new Size(1366, 860);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;

        navegador.DefaultBackgroundColor = Fundo;
        Controls.Add(navegador);
        Load += async (_, _) => await IniciarAsync();
    }

    private async Task IniciarAsync()
    {
        try
        {
            await navegador.EnsureCoreWebView2Async(await Visual.AmbienteAsync());
        }
        catch (WebView2RuntimeNotFoundException)
        {
            AbrirNoNavegadorComoReserva();
            return;
        }

        var core = navegador.CoreWebView2;
        Visual.Configurar(core, endereco);
        core.DocumentTitleChanged += (_, _) => Text = Visual.Titulo(core.DocumentTitle);
        navegador.Source = endereco;
    }

    /// <summary>
    /// Computador sem o WebView2 (raro: Windows 10 muito desatualizado). O sistema abre no navegador
    /// e esta janela fica aberta só para manter o sistema ligado.
    /// </summary>
    private void AbrirNoNavegadorComoReserva()
    {
        navegador.Visible = false;
        var aviso = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 12f),
            Text = "O sistema foi aberto no navegador.\n\n" +
                   "Mantenha esta janela aberta enquanto usa o sistema: fechando, ele desliga.\n\n" +
                   "Para abrir dentro do programa, instale o \"Microsoft Edge WebView2 Runtime\"\n" +
                   "(gratuito, no site da Microsoft) e abra o Dani Gestão de novo."
        };
        var botao = new Button { Text = "Abrir no navegador de novo", AutoSize = true, Dock = DockStyle.Bottom, Height = 48 };
        botao.Click += (_, _) => Visual.AbrirFora(endereco.ToString());
        Controls.Add(botao);
        Controls.Add(aviso); // o que preenche (Fill) entra por último
        WindowState = FormWindowState.Normal;
        Size = new Size(720, 420);
        Visual.AbrirFora(endereco.ToString());
    }
}

/// <summary>
/// Janela extra para links que abrem em outra aba (orçamento em PDF, fotos da arte, catálogo).
/// Usa o mesmo login da janela principal.
/// </summary>
public class JanelaSecundaria : Form
{
    private readonly WebView2 navegador = new() { Dock = DockStyle.Fill };

    public JanelaSecundaria()
    {
        Text = JanelaPrincipal.NomePrograma;
        Icon = Visual.IconeDoPrograma();
        BackColor = JanelaPrincipal.Fundo;
        Size = new Size(1200, 820);
        StartPosition = FormStartPosition.CenterScreen;
        navegador.DefaultBackgroundColor = JanelaPrincipal.Fundo;
        Controls.Add(navegador);
    }

    /// <summary>Prepara o WebView2 (mesmo ambiente da janela principal) e devolve o motor para receber a página.</summary>
    public async Task<CoreWebView2> PrepararAsync(Uri origem)
    {
        await navegador.EnsureCoreWebView2Async(await Visual.AmbienteAsync());
        var core = navegador.CoreWebView2;
        Visual.Configurar(core, origem);
        core.DocumentTitleChanged += (_, _) => Text = Visual.Titulo(core.DocumentTitle);
        core.WindowCloseRequested += (_, _) => Close(); // window.close() na página
        return core;
    }
}

/// <summary>Configurações comuns das janelas do programa.</summary>
internal static class Visual
{
    private static Task<CoreWebView2Environment>? ambiente;

    /// <summary>
    /// Um único ambiente do WebView2 para todas as janelas (mesmo login).
    /// Os dados do WebView2 ficam em %LocalAppData%\DaniGestao (a pasta do programa pode não aceitar gravação).
    /// </summary>
    public static Task<CoreWebView2Environment> AmbienteAsync() =>
        ambiente ??= CoreWebView2Environment.CreateAsync(null,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DaniGestao", "WebView2"));

    public static void Configurar(CoreWebView2 core, Uri origem)
    {
        var config = core.Settings;
        config.AreDevToolsEnabled = Debugger.IsAttached;   // F12 só quando estiver depurando no Visual Studio
        config.IsStatusBarEnabled = false;
        config.IsZoomControlEnabled = true;                // Ctrl + roda do mouse
        config.AreBrowserAcceleratorKeysEnabled = true;    // F5, Ctrl+P (imprimir), Ctrl+F (procurar)

        // Links de fora (WhatsApp, Instagram, e-mail) abrem no navegador/aplicativo do computador
        core.NavigationStarting += (_, e) =>
        {
            if (Interno(e.Uri, origem)) return;
            e.Cancel = true;
            AbrirFora(e.Uri);
        };

        // Links com target="_blank": de fora → navegador; do sistema → janela extra do programa
        core.NewWindowRequested += async (_, e) =>
        {
            if (!Interno(e.Uri, origem))
            {
                e.Handled = true;
                AbrirFora(e.Uri);
                return;
            }

            var adiamento = e.GetDeferral();
            try
            {
                var janela = new JanelaSecundaria();
                janela.Show();
                e.NewWindow = await janela.PrepararAsync(origem);
                e.Handled = true;
            }
            finally
            {
                adiamento.Complete();
            }
        };
    }

    /// <summary>Endereço do próprio sistema (ou interno do navegador, como blob: do PDF).</summary>
    private static bool Interno(string endereco, Uri origem)
    {
        if (!Uri.TryCreate(endereco, UriKind.Absolute, out var uri)) return true;
        if (uri.Scheme is "about" or "blob" or "data" or "javascript") return true;
        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
               && string.Equals(uri.Host, origem.Host, StringComparison.OrdinalIgnoreCase)
               && uri.Port == origem.Port;
    }

    public static void AbrirFora(string endereco)
    {
        try
        {
            Process.Start(new ProcessStartInfo(endereco) { UseShellExecute = true });
        }
        catch
        {
            // sem programa para abrir esse tipo de link: ignora
        }
    }

    /// <summary>"Painel • Dani Daoud Gestão" → título da janela.</summary>
    public static string Titulo(string? tituloPagina) =>
        string.IsNullOrWhiteSpace(tituloPagina) ? JanelaPrincipal.NomePrograma : tituloPagina;

    public static Icon? IconeDoPrograma()
    {
        try
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            return null;
        }
    }
}
