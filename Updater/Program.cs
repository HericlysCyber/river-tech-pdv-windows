using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Forms;

namespace RiverTech.Updater;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (!args.Contains("--apply-pending", StringComparer.OrdinalIgnoreCase)) return 0;
        try { return ApplyPendingUpdate(); }
        catch (Exception ex)
        {
            MessageBox.Show("Não foi possível concluir a atualização do River Tech PDV.\n\n" + ex.Message +
                "\n\nA instalação atual foi mantida. Você pode tentar novamente pelo botão Atualizar sistema.",
                "Atualizador River Tech", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static int ApplyPendingUpdate()
    {
        var updateFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RiverTech", "PDV", "Updates");
        var pendingPath = Path.Combine(updateFolder, "pending-update.json");
        if (!File.Exists(pendingPath)) return 0;
        var pending = JsonSerializer.Deserialize<PendingUpdate>(File.ReadAllText(pendingPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("O arquivo de atualização pendente está inválido.");
        if (!string.IsNullOrWhiteSpace(pending.ScheduledAtLocal) && DateTime.TryParse(pending.ScheduledAtLocal, out var scheduled) && DateTime.Now < scheduled)
            return 0;
        if (!File.Exists(pending.InstallerPath)) throw new FileNotFoundException("O instalador baixado não foi encontrado.", pending.InstallerPath);

        using (var stream = File.OpenRead(pending.InstallerPath))
        {
            var actual = Convert.ToHexString(SHA256.HashData(stream));
            if (!actual.Equals(pending.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A integridade do instalador não confere. Por segurança, ele não será executado.");
        }

        var running = Process.GetProcessesByName("RiverTech.PDV");
        if (running.Length > 0)
        {
            MessageBox.Show("A atualização " + pending.Version + " está pronta.\n\nSalve seu trabalho e feche todas as janelas do River Tech PDV. A instalação continuará assim que o sistema for fechado.",
                "Atualização River Tech agendada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        var deadline = DateTime.Now.AddHours(8);
        while (DateTime.Now < deadline)
        {
            running = Process.GetProcessesByName("RiverTech.PDV");
            if (running.Length == 0) break;
            foreach (var process in running) process.Dispose();
            Thread.Sleep(TimeSpan.FromSeconds(5));
        }
        running = Process.GetProcessesByName("RiverTech.PDV");
        if (running.Length > 0)
        {
            foreach (var process in running) process.Dispose();
            throw new TimeoutException("O River Tech PDV permaneceu aberto por mais de 8 horas. A atualização continua pendente.");
        }

        var setup = new ProcessStartInfo(pending.InstallerPath,
            "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS")
        { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(pending.InstallerPath)! };
        using var installer = Process.Start(setup) ?? throw new InvalidOperationException("O instalador não pôde ser iniciado.");
        installer.WaitForExit();
        if (installer.ExitCode != 0)
            throw new InvalidOperationException("O instalador retornou o código " + installer.ExitCode + ". A atualização não foi confirmada.");

        try { File.Delete(pendingPath); } catch { }
        try
        {
            using var taskDelete = Process.Start(new ProcessStartInfo("schtasks.exe", "/Delete /TN \"RiverTechPDV-Update\" /F") { UseShellExecute = false, CreateNoWindow = true });
            taskDelete?.WaitForExit(5000);
        }
        catch { }
        return 0;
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
