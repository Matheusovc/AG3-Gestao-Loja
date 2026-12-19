using System;
using System.Data.SQLite;
using System.IO;

namespace AG3.Data
{
    /// <summary>
    /// Resolve o caminho do banco de dados e garante que o schema exista.
    /// O banco fica em %ProgramData%\AG3\database\ag3.db, independente de onde o
    /// executável foi instalado, para sobreviver a reinstalação/atualização do programa.
    /// </summary>
    public static class Database
    {
        public static string PastaDados { get; private set; }
        public static string CaminhoArquivo { get; private set; }
        public static string PastaBackups { get; private set; }

        static Database()
        {
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            ConfigurarPastas(Path.Combine(programData, "AG3", "database"), Path.Combine(programData, "AG3", "backups"));
        }

        /// <summary>
        /// Só para os testes automatizados: redireciona o banco para uma pasta isolada,
        /// evitando que os testes leiam/gravem no banco real da loja.
        /// </summary>
        public static void ConfigurarPastas(string pastaDados, string pastaBackups)
        {
            PastaDados = pastaDados;
            PastaBackups = pastaBackups;
            Directory.CreateDirectory(PastaDados);
            Directory.CreateDirectory(PastaBackups);
            CaminhoArquivo = Path.Combine(PastaDados, "ag3.db");
        }

        public static SQLiteConnection AbrirConexao()
        {
            var connectionString = new SQLiteConnectionStringBuilder
            {
                DataSource = CaminhoArquivo,
                ForeignKeys = true,
                JournalMode = SQLiteJournalModeEnum.Wal
            }.ConnectionString;

            var conn = new SQLiteConnection(connectionString);
            conn.Open();
            return conn;
        }

        public static void Inicializar()
        {
            using (var conn = AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = Schema.CriarTabelasSql;
                cmd.ExecuteNonQuery();
            }
        }
    }
}
