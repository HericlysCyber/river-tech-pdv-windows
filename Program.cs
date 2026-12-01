using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;

namespace RiverTech.PDV.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    private const string VirtualHost = "pdv.rivertech.local";
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill };
    private CoreWebView2Environment? environment;
    private string contentRoot = "";

    public MainForm()
    {
        Text = "River Tech PDV";
        Width = 1366;
        Height = 850;
        MinimumSize = new Size(1024, 700);
        StartPosition = FormStartPosition.CenterScreen;
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "rivertech.ico")))
            Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "rivertech.ico"));

        var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
        var updateButton = new ToolStripButton("Atualizar sistema")
        { ToolTipText = "Verificar e instalar atualizações do River Tech PDV" };
        updateButton.Click += async (_, _) => await CheckUpdatesAsync(silent: false);
        toolbar.Items.Add(updateButton);
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(new ToolStripLabel($"River Tech PDV — versão {UpdateManager.CurrentVersion}"));
        Controls.Add(browser);
        Controls.Add(toolbar);
        Shown += async (_, _) => await InitializeBrowserAsync();
    }

    private async Task CheckUpdatesAsync(bool silent)
    {
        if (IsDisposed) return;
        await UpdateManager.CheckAndOfferAsync(this, silent);
    }

    private async Task InitializeBrowserAsync()
    {
        try
        {
            contentRoot = AppContext.BaseDirectory;
            var loginFile = Path.Combine(contentRoot, "PDV", "index.html");
            if (!File.Exists(loginFile))
                throw new FileNotFoundException("Os arquivos do PDV não foram encontrados junto ao aplicativo.", loginFile);

            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RiverTech", "PDV", "WebView2");
            Directory.CreateDirectory(userData);

            environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userData);
            await browser.EnsureCoreWebView2Async(environment);
            browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
            browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VirtualHost, contentRoot, CoreWebView2HostResourceAccessKind.Allow);

            browser.CoreWebView2.NavigationStarting += (_, e) =>
            {
                if (!IsAppUrl(e.Uri))
                {
                    e.Cancel = true;
                    OpenExternal(e.Uri);
                }
            };
            browser.CoreWebView2.NewWindowRequested += HandleNewWindowRequested;
            browser.CoreWebView2.ProcessFailed += (_, _) =>
                MessageBox.Show(this,
                    "O componente de navegação do PDV encontrou uma falha. Feche e abra o River Tech PDV novamente.",
                    "River Tech PDV", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            browser.Source = new Uri($"https://{VirtualHost}/PDV/index.html");
            _ = CheckUpdatesAsync(silent: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Não foi possível iniciar o River Tech PDV.\n\n" + ex.Message +
                "\n\nVerifique se o Microsoft Edge WebView2 Runtime está instalado.",
                "Inicialização do River Tech PDV", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    private static bool IsAppUrl(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
               uri.Scheme == Uri.UriSchemeHttps &&
               uri.Host.Equals(VirtualHost, StringComparison.OrdinalIgnoreCase);
    }

    private static void OpenExternal(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme is not ("https" or "http" or "mailto")) return;
        try { Process.Start(new ProcessStartInfo(value) { UseShellExecute = true }); }
        catch { /* O navegador externo pode não estar configurado. */ }
    }

    private async void HandleNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        try
        {
            var popup = new PopupForm(environment!, VirtualHost, contentRoot);
            await popup.InitializeAsync();
            e.NewWindow = popup.Browser.CoreWebView2;
            popup.Show(this);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível abrir a janela auxiliar do PDV.\n" + ex.Message,
                "River Tech PDV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { deferral.Complete(); }
    }
}

internal sealed class PopupForm : Form
{
    private readonly CoreWebView2Environment environment;
    private readonly string virtualHost;
    private readonly string contentRoot;
    public WebView2 Browser { get; } = new() { Dock = DockStyle.Fill };

    public PopupForm(CoreWebView2Environment environment, string virtualHost, string contentRoot)
    {
        this.environment = environment;
        this.virtualHost = virtualHost;
        this.contentRoot = contentRoot;
        Text = "River Tech PDV — Janela auxiliar";
        Width = 850;
        Height = 900;
        StartPosition = FormStartPosition.CenterParent;
        Controls.Add(Browser);
    }

    public async Task InitializeAsync()
    {
        await Browser.EnsureCoreWebView2Async(environment);
        Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
        Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
        Browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
            virtualHost, contentRoot, CoreWebView2HostResourceAccessKind.Allow);
        Browser.CoreWebView2.NavigationStarting += (_, e) =>
        {
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || !uri.Host.Equals(virtualHost, StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var external) && external.Scheme is "https" or "http")
                {
                    try { Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true }); } catch { }
                }
            }
        };
        Browser.CoreWebView2.NewWindowRequested += async (_, e) =>
        {
            var d = e.GetDeferral();
            try
            {
                var child = new PopupForm(environment, virtualHost, contentRoot);
                await child.InitializeAsync();
                e.NewWindow = child.Browser.CoreWebView2;
                child.Show(this);
            }
            finally { d.Complete(); }
        };
        Browser.CoreWebView2.WindowCloseRequested += (_, _) => Close();
    }
}
