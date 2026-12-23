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
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = Schema.CriarTabelasSql;
                    cmd.ExecuteNonQuery();
                }
                MigrarVendaItemProdutoOpcional(conn);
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
            bool produtoIdObrigatorio = false;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(VendaItem)";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        // colunas do PRAGMA: cid, name, type, notnull, dflt_value, pk
                        if (string.Equals(Convert.ToString(r["name"]), "ProdutoId", StringComparison.OrdinalIgnoreCase))
                        {
                            produtoIdObrigatorio = Convert.ToInt32(r["notnull"]) == 1;
                            break;
                        }
                    }
                }
            }

            if (!produtoIdObrigatorio)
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
