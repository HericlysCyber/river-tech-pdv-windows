using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;

namespace RiverTech.Updater;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (!args.Contains("--apply-pending", StringComparer.OrdinalIgnoreCase))
            return 0;

        using var mutex = new Mutex(false, @"Local\RiverTechPDVUpdater");
        bool ownsMutex = false;

        try
        {
            // Impede duas atualizações simultâneas.
            try
            {
                ownsMutex = mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                // O processo anterior terminou inesperadamente.
                // O mutex foi adquirido e podemos continuar.
                ownsMutex = true;
            }

            if (!ownsMutex)
                return 0;

            return ApplyPendingUpdate();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Não foi possível concluir a atualização do River Tech PDV.\n\n" +
                ex.Message +
                "\n\nA instalação atual foi mantida. Você pode tentar novamente pelo botão Atualizar sistema.",
                "Atualizador River Tech",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);

            return 1;
        }
        finally
        {
            if (ownsMutex)
                mutex.ReleaseMutex();
        }
    }

    private static int ApplyPendingUpdate()
    {
        var updateFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RiverTech",
            "PDV",
            "Updates");

        var pendingPath = Path.Combine(updateFolder, "pending-update.json");

        if (!File.Exists(pendingPath))
            return 0;

        var pending = JsonSerializer.Deserialize<PendingUpdate>(
            File.ReadAllText(pendingPath),
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            })
            ?? throw new InvalidDataException(
                "O arquivo de atualização pendente está inválido.");

        if (!string.IsNullOrWhiteSpace(pending.ScheduledAtLocal) &&
            DateTime.TryParse(pending.ScheduledAtLocal, out var scheduled) &&
            DateTime.Now < scheduled)
        {
            return 0;
        }

        if (!File.Exists(pending.InstallerPath))
        {
            throw new FileNotFoundException(
                "O instalador baixado não foi encontrado.",
                pending.InstallerPath);
        }

        // Confere a integridade do instalador antes de executá-lo.
        using (var stream = File.OpenRead(pending.InstallerPath))
        {
            var actual = Convert.ToHexString(SHA256.HashData(stream));

            if (!actual.Equals(
                pending.Sha256,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "A integridade do instalador não confere. " +
                    "Por segurança, ele não será executado.");
            }
        }

        var running = Process.GetProcessesByName("RiverTech.PDV");

        if (running.Length > 0)
        {
            MessageBox.Show(
                "A atualização " + pending.Version + " está pronta.\n\n" +
                "Salve seu trabalho e feche todas as janelas do River Tech PDV. " +
                "A instalação continuará assim que o sistema for fechado.",
                "Atualização River Tech agendada",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        foreach (var process in running)
            process.Dispose();

        // Aguarda o fechamento do PDV por até oito horas.
        var deadline = DateTime.Now.AddHours(8);

        while (DateTime.Now < deadline)
        {
            running = Process.GetProcessesByName("RiverTech.PDV");

            if (running.Length == 0)
                break;

            foreach (var process in running)
                process.Dispose();

            Thread.Sleep(TimeSpan.FromSeconds(5));
        }

        running = Process.GetProcessesByName("RiverTech.PDV");

        if (running.Length > 0)
        {
            foreach (var process in running)
                process.Dispose();

            throw new TimeoutException(
                "O River Tech PDV permaneceu aberto por mais de 8 horas. " +
                "A atualização continua pendente.");
        }

        // Executa o instalador e solicita autorização administrativa,
        // quando necessária.
        var setup = new ProcessStartInfo(
            pending.InstallerPath,
            "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS")
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Path.GetDirectoryName(pending.InstallerPath)!
        };

        using var installer = Process.Start(setup)
            ?? throw new InvalidOperationException(
                "O instalador não pôde ser iniciado.");

        installer.WaitForExit();

        if (installer.ExitCode != 0)
        {
            throw new InvalidOperationException(
                "O instalador retornou o código " +
                installer.ExitCode +
                ". A atualização não foi confirmada.");
        }

        // Limpa os dados pendentes somente após a instalação bem-sucedida.
        try
        {
            File.Delete(pendingPath);
        }
        catch
        {
            // A limpeza poderá ser feita posteriormente.
        }

        // Remove a tarefa de recuperação após o sucesso.
        try
        {
            using var taskDelete = Process.Start(
                new ProcessStartInfo(
                    "schtasks.exe",
                    "/Delete /TN \"RiverTechPDV-Update\" /F")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                });

            taskDelete?.WaitForExit(5000);
        }
        catch
        {
            // A tarefa poderá ser removida em uma execução posterior.
        }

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