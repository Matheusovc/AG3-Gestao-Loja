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

        /// <summary>Caminho do último backup automático feito antes de uma atualização de schema (null se não houve).</summary>
        public static string UltimoBackupPreAtualizacao { get; private set; }

        public static void Inicializar()
        {
            using (var conn = AbrirConexao())
            {
                // Banco já em uso (com vendas/produtos) que precisa de alguma migração?
                // Se sim, faz uma cópia completa ANTES de alterar qualquer coisa. Se o
                // backup falhar, a migração não é executada (o erro sobe e o app não abre),
                // garantindo que nunca se altera o banco de produção sem cópia de segurança.
                bool bancoEmUso = TabelaExiste(conn, "Venda");
                if (bancoEmUso && ExisteMigracaoPendente(conn))
                    UltimoBackupPreAtualizacao = BackupPreAtualizacao(conn);

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = Schema.CriarTabelasSql;
                    cmd.ExecuteNonQuery();
                }
                MigrarVendaItemProdutoOpcional(conn);
                MigrarParcelasPagamento(conn);
            }
        }

        private static bool ExisteMigracaoPendente(SQLiteConnection conn) =>
            ColunaObrigatoria(conn, "VendaItem", "ProdutoId")
            || !ColunaExiste(conn, "VendaPagamento", "Parcelas")
            || !TabelaExiste(conn, "VendaEdicao");

        private static string BackupPreAtualizacao(SQLiteConnection conn)
        {
            var destino = Path.Combine(PastaBackups, $"pre_atualizacao_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"VACUUM INTO '{destino.Replace("'", "''")}'";
                cmd.ExecuteNonQuery();
            }
            if (!File.Exists(destino) || new FileInfo(destino).Length == 0)
                throw new IOException("Não foi possível criar o backup de segurança antes da atualização do banco. Nada foi alterado.");
            return destino;
        }

        private static bool TabelaExiste(SQLiteConnection conn, string tabela)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @nome";
                cmd.Parameters.AddWithValue("@nome", tabela);
                return (long)cmd.ExecuteScalar() > 0;
            }
        }

        private static bool ColunaExiste(SQLiteConnection conn, string tabela, string coluna) =>
            InfoColuna(conn, tabela, coluna) != null;

        private static bool ColunaObrigatoria(SQLiteConnection conn, string tabela, string coluna) =>
            InfoColuna(conn, tabela, coluna) == true;

        /// <summary>null = coluna não existe; true = NOT NULL; false = aceita nulo.</summary>
        private static bool? InfoColuna(SQLiteConnection conn, string tabela, string coluna)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"PRAGMA table_info({tabela})";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        // colunas do PRAGMA: cid, name, type, notnull, dflt_value, pk
                        if (string.Equals(Convert.ToString(r["name"]), coluna, StringComparison.OrdinalIgnoreCase))
                            return Convert.ToInt32(r["notnull"]) == 1;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Migração aditiva e idempotente: adiciona o número de parcelas aos pagamentos.
        /// Pagamentos antigos ficam com 1 (à vista), que é exatamente o que eles eram.
        /// </summary>
        private static void MigrarParcelasPagamento(SQLiteConnection conn)
        {
            if (ColunaExiste(conn, "VendaPagamento", "Parcelas"))
                return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "ALTER TABLE VendaPagamento ADD COLUMN Parcelas INTEGER NOT NULL DEFAULT 1";
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Migração idempotente e segura: em bancos antigos a coluna VendaItem.ProdutoId
        /// era NOT NULL (não permitia venda sem cadastro). Aqui a tabela é recriada com
        /// ProdutoId opcional, preservando TODAS as vendas já registradas, dentro de uma
        /// transação (se algo falhar, faz rollback e nada é perdido). Bancos novos já
        /// nascem corretos e esta migração simplesmente não faz nada.
        /// </summary>
        private static void MigrarVendaItemProdutoOpcional(SQLiteConnection conn)
        {
            if (!ColunaObrigatoria(conn, "VendaItem", "ProdutoId"))
                return; // já está opcional (banco novo ou já migrado)

            using (var tx = conn.BeginTransaction())
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"
CREATE TABLE VendaItem_novo (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    VendaId INTEGER NOT NULL REFERENCES Venda(Id),
    ProdutoId INTEGER NULL REFERENCES Produto(Id),
    CodigoProduto TEXT NOT NULL,
    NomeProduto TEXT NOT NULL,
    Quantidade INTEGER NOT NULL,
    PrecoUnitario NUMERIC NOT NULL,
    PrecoCustoUnitario NUMERIC NOT NULL
);
INSERT INTO VendaItem_novo (Id, VendaId, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario)
    SELECT Id, VendaId, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario FROM VendaItem;
DROP TABLE VendaItem;
ALTER TABLE VendaItem_novo RENAME TO VendaItem;
CREATE INDEX IF NOT EXISTS IX_VendaItem_VendaId ON VendaItem(VendaId);
";
                cmd.ExecuteNonQuery();
                tx.Commit();
            }
        }
    }
}
