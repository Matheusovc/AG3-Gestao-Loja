using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AG3.Data
{
    public class BackupService
    {
        /// <summary>
        /// Gera uma cópia consistente do banco (mesmo com o app aberto) usando
        /// "VACUUM INTO", na pasta padrão de backups e, se informada, também numa
        /// pasta extra (ex.: pendrive) escolhida pelo usuário.
        /// </summary>
        public string CriarBackup(string pastaExtra = null)
        {
            var nomeArquivo = $"ag3_{DateTime.Now:yyyyMMdd_HHmmss}.db";
            var caminhoPrincipal = Path.Combine(Database.PastaBackups, nomeArquivo);
            VacuumInto(caminhoPrincipal);

            if (!string.IsNullOrWhiteSpace(pastaExtra) && Directory.Exists(pastaExtra))
            {
                try
                {
                    File.Copy(caminhoPrincipal, Path.Combine(pastaExtra, nomeArquivo), overwrite: true);
                }
                catch
                {
                    // Pasta extra (ex.: pendrive) pode estar indisponível; o backup principal já foi feito.
                }
            }

            return caminhoPrincipal;
        }

        private void VacuumInto(string destino)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                var caminhoEscapado = destino.Replace("'", "''");
                cmd.CommandText = $"VACUUM INTO '{caminhoEscapado}'";
                cmd.ExecuteNonQuery();
            }
        }

        public List<FileInfo> ListarBackups()
        {
            return new DirectoryInfo(Database.PastaBackups)
                .GetFiles("ag3_*.db")
                .OrderByDescending(f => f.LastWriteTime)
                .ToList();
        }

        public void LimparBackupsAntigos(int diasManter)
        {
            var limite = DateTime.Now.AddDays(-diasManter);
            foreach (var arquivo in ListarBackups().Where(f => f.LastWriteTime < limite))
            {
                try { arquivo.Delete(); } catch { /* ignora falha pontual de exclusão */ }
            }
        }

        /// <summary>
        /// Restaura um backup por cima do banco atual. Antes de sobrescrever, guarda uma
        /// cópia de segurança do banco atual (pré-restauração) para não perder dados em
        /// caso de engano.
        /// </summary>
        public void Restaurar(string caminhoBackup)
        {
            if (!File.Exists(caminhoBackup))
                throw new FileNotFoundException("Arquivo de backup não encontrado.", caminhoBackup);

            var copiaSeguranca = Path.Combine(Database.PastaBackups, $"pre_restauracao_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            if (File.Exists(Database.CaminhoArquivo))
                File.Copy(Database.CaminhoArquivo, copiaSeguranca, overwrite: true);

            File.Copy(caminhoBackup, Database.CaminhoArquivo, overwrite: true);

            // Remove eventuais arquivos auxiliares do modo WAL (-wal/-shm) da conexão
            // anterior: se ficassem, o SQLite tentaria reaplicá-los por cima do arquivo
            // recém-restaurado e desfaria a restauração.
            foreach (var sufixo in new[] { "-wal", "-shm" })
            {
                var caminhoAuxiliar = Database.CaminhoArquivo + sufixo;
                if (File.Exists(caminhoAuxiliar))
                    File.Delete(caminhoAuxiliar);
            }
        }
    }
}
