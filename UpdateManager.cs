using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;

namespace RiverTech.PDV.Desktop;

internal static class UpdateManager
{
    private const string Repository = "HericlysCyber/river-tech-pdv-windows";
    private const string LatestReleaseApi = "https://api.github.com/repos/HericlysCyber/river-tech-pdv-windows/releases/latest";
    private const string TaskName = "RiverTechPDV-Update";
    private static readonly HttpClient Http = CreateHttpClient();
    public static string CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.1";
    private static string UpdateFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RiverTech", "PDV", "Updates");
    private static string PendingFile => Path.Combine(UpdateFolder, "pending-update.json");
    private static string UpdaterPath => Path.Combine(AppContext.BaseDirectory, "Updater", "RiverTech.Updater.exe");

   private static string StagedUpdaterPath =>
    Path.Combine(UpdateFolder, "RiverTech.Updater.exe");

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RiverTechPDV", CurrentVersionSafe()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    private static string CurrentVersionSafe() => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.1";

    public static async Task CheckAndOfferAsync(Form owner, bool silent)
    {
        try
        {
            using var response = await Http.GetAsync(LatestReleaseApi);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                if (!silent) MessageBox.Show(owner, "Ainda não existe uma atualização publicada pela River Tech.", "Atualizações", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync();
            var release = await JsonSerializer.DeserializeAsync<GitHubRelease>(stream, JsonOptions);
            if (release is null || release.Draft || release.Prerelease || string.IsNullOrWhiteSpace(release.TagName))
            {
                if (!silent) MessageBox.Show(owner, "Não foi encontrada uma versão estável disponível.", "Atualizações", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var versionText = release.TagName.TrimStart('v', 'V');
            if (!Version.TryParse(versionText, out var latestVersion))
                throw new InvalidDataException("A versão publicada no GitHub está em formato inválido.");
            if (!Version.TryParse(CurrentVersion, out var currentVersion)) currentVersion = new Version(0, 2, 1);
            if (latestVersion <= currentVersion)
            {
                if (!silent) MessageBox.Show(owner, $"O River Tech PDV já está atualizado.\nVersão instalada: {CurrentVersion}", "Atualizações", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var installer = release.Assets.FirstOrDefault(a => a.Name.StartsWith("Instalador_River_Tech_PDV_", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            if (installer is null) throw new InvalidDataException("A versão foi publicada, mas o instalador do River Tech PDV não foi anexado ao lançamento.");
            var checksum = release.Assets.FirstOrDefault(a => a.Name.Equals(installer.Name + ".sha256", StringComparison.OrdinalIgnoreCase));
            if (checksum is null) throw new InvalidDataException("O arquivo de verificação SHA-256 não foi anexado à versão. A atualização foi bloqueada por segurança.");
            ValidateReleaseAssetUrl(installer.BrowserDownloadUrl);
            ValidateReleaseAssetUrl(checksum.BrowserDownloadUrl);

            using var dialog = new UpdatePromptForm(versionText, release.Body ?? "Esta versão contém melhorias e correções.");
            if (dialog.ShowDialog(owner) != DialogResult.OK) return;

            owner.Cursor = Cursors.WaitCursor;
            try
            {
                Directory.CreateDirectory(UpdateFolder);
                var localInstaller = Path.Combine(UpdateFolder, installer.Name);
                var localChecksum = Path.Combine(UpdateFolder, checksum.Name);
                await DownloadFileAsync(installer.BrowserDownloadUrl, localInstaller);
                await DownloadFileAsync(checksum.BrowserDownloadUrl, localChecksum);
                var expectedHash = (await File.ReadAllTextAsync(localChecksum)).Trim().Split(new[] { ' ', '\t', '\r', '\n', '*' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (expectedHash is null || expectedHash.Length != 64 || !expectedHash.All(Uri.IsHexDigit))
                    throw new InvalidDataException("O arquivo SHA-256 da atualização está inválido.");
                var actualHash = await CalculateSha256Async(localInstaller);
                if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A verificação de integridade falhou. O instalador foi rejeitado e não será executado.");

                if (!File.Exists(UpdaterPath))
    throw new FileNotFoundException(
        "O componente atualizador não foi encontrado. Reinstale o River Tech PDV.",
        UpdaterPath);

Directory.CreateDirectory(UpdateFolder);

// Executa uma cópia fora da pasta de instalação.
// Assim, o instalador poderá substituir o atualizador original.
File.Copy(UpdaterPath, StagedUpdaterPath, true);

                var pending = new PendingUpdate
                {
                    Version = versionText,
                    InstallerPath = localInstaller,
                    Sha256 = expectedHash,
                    ScheduledAtLocal = dialog.Choice == UpdateChoice.Schedule ? dialog.ScheduledAt.ToString("O") : null,
                    ReleaseNotes = release.Body ?? string.Empty
                };
                await File.WriteAllTextAsync(PendingFile, JsonSerializer.Serialize(pending, JsonOptions));

                if (dialog.Choice == UpdateChoice.Schedule)
{
    CreateScheduledTask(dialog.ScheduledAt);

    MessageBox.Show(owner,
        $"Atualização {versionText} agendada para {dialog.ScheduledAt:dd/MM/yyyy 'às' HH:mm}.\n\n" +
        "O atualizador aguardará o fechamento do PDV. " +
        "Se o computador estiver desligado, tentará novamente quando o usuário entrar no Windows após o horário agendado.",
        "Atualização agendada",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information);
}
else
{
    // Registra uma tarefa de recuperação também para atualização imediata.
    CreateScheduledTask(DateTime.Now.AddMinutes(1));

    Process.Start(new ProcessStartInfo(
        StagedUpdaterPath,
        "--apply-pending")
    {
        UseShellExecute = true,
        WorkingDirectory = UpdateFolder
    });

    owner.BeginInvoke(new Action(owner.Close));
}

            }
            finally { if (!owner.IsDisposed) owner.Cursor = Cursors.Default; }
        }
        catch (Exception ex)
        {
            if (!silent && !owner.IsDisposed)
                MessageBox.Show(owner, "Não foi possível verificar ou preparar a atualização.\n\n" + ex.Message,
                    "Atualizações River Tech", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void ValidateReleaseAssetUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
            !uri.AbsolutePath.StartsWith("/HericlysCyber/river-tech-pdv-windows/releases/download/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("O endereço do arquivo de atualização não pertence ao repositório oficial da River Tech.");
    }

    private static async Task DownloadFileAsync(string url, string destination)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var temp = destination + ".download";
        await using (var source = await response.Content.ReadAsStreamAsync())
        await using (var target = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            await source.CopyToAsync(target);
        File.Move(temp, destination, true);
    }

    private static async Task<string> CalculateSha256Async(string path)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream);
        return Convert.ToHexString(hash);
    }

    private static void CreateScheduledTask(DateTime scheduledAt)
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? throw new InvalidOperationException("Não foi possível identificar o usuário atual do Windows.");
        var updater = StagedUpdaterPath;

if (!File.Exists(updater))
    throw new FileNotFoundException(
        "A cópia temporária do atualizador não foi encontrada.",
        updater);

        var localSchedule = DateTime.SpecifyKind(scheduledAt, DateTimeKind.Local);
        var start = localSchedule.ToString("yyyy-MM-dd'T'HH:mm:ss");
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        var task = new XDocument(new XElement(ns + "Task", new XAttribute("version", "1.4"),
            new XElement(ns + "RegistrationInfo", new XElement(ns + "Description", "Atualização agendada do River Tech PDV")),
            new XElement(ns + "Triggers",
                new XElement(ns + "CalendarTrigger", new XElement(ns + "StartBoundary", start), new XElement(ns + "Enabled", "true"),
                    new XElement(ns + "ScheduleByDay", new XElement(ns + "DaysInterval", "1"))),
                new XElement(ns + "LogonTrigger", new XElement(ns + "Enabled", "true"))),
            new XElement(ns + "Principals", new XElement(ns + "Principal", new XAttribute("id", "Author"),
                new XElement(ns + "UserId", sid), new XElement(ns + "LogonType", "InteractiveToken"), new XElement(ns + "RunLevel", "LeastPrivilege"))),
            new XElement(ns + "Settings", new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
                new XElement(ns + "StartWhenAvailable", "true"), new XElement(ns + "DisallowStartIfOnBatteries", "false"),
                new XElement(ns + "StopIfGoingOnBatteries", "false"), new XElement(ns + "ExecutionTimeLimit", "PT0S"),
                new XElement(ns + "Enabled", "true"), new XElement(ns + "AllowStartOnDemand", "true")),
            new XElement(ns + "Actions", new XAttribute("Context", "Author"), new XElement(ns + "Exec",
                new XElement(ns + "Command", updater), new XElement(ns + "Arguments", "--apply-pending"),
                new XElement(ns + "WorkingDirectory", Path.GetDirectoryName(updater)!)))));
        var xmlPath = Path.Combine(UpdateFolder, "scheduled-task.xml");
        task.Save(xmlPath);
        RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{xmlPath}\" /F");
    }

    private static void DeleteScheduledTask()
    {
        try { RunSchtasks($"/Delete /TN \"{TaskName}\" /F", ignoreFailure: true); } catch { }
    }

    private static void RunSchtasks(string arguments, bool ignoreFailure = false)
    {
        using var process = Process.Start(new ProcessStartInfo("schtasks.exe", arguments)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })
            ?? throw new InvalidOperationException("Não foi possível iniciar o Agendador de Tarefas do Windows.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 && !ignoreFailure)
            throw new InvalidOperationException("O Windows não conseguiu registrar a atualização agendada. " + (error + " " + output).Trim());
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        public string? Body { get; set; }
        public bool Draft { get; set; }
        public bool Prerelease { get; set; }
        public List<GitHubAsset> Assets { get; set; } = new();
    }
    private sealed class GitHubAsset
    {
        public string Name { get; set; } = string.Empty;
        [JsonPropertyName("browser_download_url")] public string BrowserDownloadUrl { get; set; } = string.Empty;
    }
    private sealed class PendingUpdate
    {
        public string Version { get; set; } = string.Empty;
        public string InstallerPath { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public string? ScheduledAtLocal { get; set; }
        public string ReleaseNotes { get; set; } = string.Empty;
    }
}

internal enum UpdateChoice { None, InstallNow, Schedule }

internal sealed class UpdatePromptForm : Form
{
    private readonly DateTimePicker schedulePicker;
    public UpdateChoice Choice { get; private set; }
    public DateTime ScheduledAt => schedulePicker.Value;

    public UpdatePromptForm(string version, string notes)
    {
        Text = "Atualização do River Tech PDV";
        Width = 620;
        Height = 430;
        MinimumSize = new Size(560, 380);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var heading = new Label { Text = $"Nova versão disponível: {version}", Dock = DockStyle.Top, Height = 42, Font = new Font("Segoe UI", 12, FontStyle.Bold), Padding = new Padding(12, 10, 0, 0) };
        var notesBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Text = string.IsNullOrWhiteSpace(notes) ? "Melhorias e correções do River Tech PDV." : notes, BorderStyle = BorderStyle.FixedSingle };
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 112, Padding = new Padding(12) };
        var scheduleLabel = new Label { Text = "Agendar instalação para:", AutoSize = true, Left = 12, Top = 8 };
        schedulePicker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm", Width = 175, Left = 155, Top = 4, MinDate = DateTime.Now.AddMinutes(5), Value = DateTime.Now.AddHours(1) };
        var install = new Button { Text = "Atualizar agora", Width = 130, Height = 32, Left = 12, Top = 48, DialogResult = DialogResult.OK };
        install.Click += (_, _) => Choice = UpdateChoice.InstallNow;
        var schedule = new Button { Text = "Agendar instalação", Width = 145, Height = 32, Left = 150, Top = 48, DialogResult = DialogResult.OK };
        schedule.Click += (_, _) => Choice = UpdateChoice.Schedule;
        var later = new Button { Text = "Agora não", Width = 100, Height = 32, Left = 455, Top = 48, DialogResult = DialogResult.Cancel };
        later.Click += (_, _) => Choice = UpdateChoice.None;
        bottom.Controls.AddRange(new Control[] { scheduleLabel, schedulePicker, install, schedule, later });
        Controls.Add(notesBox);
        Controls.Add(bottom);
        Controls.Add(heading);
        AcceptButton = install;
        CancelButton = later;
    }
}
