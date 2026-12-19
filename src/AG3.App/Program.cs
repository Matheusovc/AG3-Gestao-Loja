using System;
using System.Linq;
using System.Windows.Forms;
using AG3.Data;
using AG3.Data.Repositories;
using Microsoft.Win32;

namespace AG3.App
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += (s, e) => MostrarErroFatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => MostrarErroFatal(e.ExceptionObject as Exception);

            if (!NetFrameworkOk())
            {
                MessageBox.Show(
                    "Este computador precisa do Microsoft .NET Framework 4.8 (ou superior) instalado para rodar o AG3.\n\n" +
                    "Baixe e instale o \"Microsoft .NET Framework 4.8\" (veja docs\\INSTALACAO.md) e tente novamente.",
                    "AG3 — Componente necessário",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                Database.Inicializar();
                FazerBackupDiarioSeNecessario();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível abrir o banco de dados local:\n\n" + ex.Message,
                    "AG3 — Erro ao iniciar", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Application.Run(new MainForm());
        }

        private static bool NetFrameworkOk()
        {
            try
            {
                using (var chave = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    var release = chave?.GetValue("Release");
                    // 528040 = .NET Framework 4.8
                    return release != null && Convert.ToInt32(release) >= 528040;
                }
            }
            catch
            {
                return true; // não bloqueia a execução por falha ao ler o registro
            }
        }

        private static void FazerBackupDiarioSeNecessario()
        {
            try
            {
                var backupService = new BackupService();
                var ultimoBackup = backupService.ListarBackups().FirstOrDefault();
                if (ultimoBackup != null && ultimoBackup.LastWriteTime.Date == DateTime.Today)
                    return; // já tem um backup de hoje

                var config = new ConfiguracaoRepository().ObterLojaConfig();
                backupService.CriarBackup(string.IsNullOrWhiteSpace(config.PastaBackup) ? null : config.PastaBackup);
                backupService.LimparBackupsAntigos(config.DiasManterBackup);
            }
            catch
            {
                // Falha no backup automático não deve impedir o uso normal do programa;
                // o usuário ainda pode fazer backup manual em Configurações.
            }
        }

        private static void MostrarErroFatal(Exception ex)
        {
            MessageBox.Show(
                "Ocorreu um erro inesperado:\n\n" + ex?.Message +
                "\n\nSe o problema continuar, contate o suporte técnico.",
                "AG3 — Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
