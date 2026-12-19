using AG3.Core.Models;

namespace AG3.Data.Repositories
{
    public class ConfiguracaoRepository
    {
        public string ObterValor(string chave, string valorPadrao = null)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Valor FROM Configuracao WHERE Chave = @chave";
                cmd.Parameters.AddWithValue("@chave", chave);
                var resultado = cmd.ExecuteScalar();
                return resultado == null ? valorPadrao : (string)resultado;
            }
        }

        public void SalvarValor(string chave, string valor)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO Configuracao (Chave, Valor) VALUES (@chave, @valor) " +
                                   "ON CONFLICT(Chave) DO UPDATE SET Valor = @valor";
                cmd.Parameters.AddWithValue("@chave", chave);
                cmd.Parameters.AddWithValue("@valor", valor);
                cmd.ExecuteNonQuery();
            }
        }

        public LojaConfig ObterLojaConfig()
        {
            return new LojaConfig
            {
                NomeLoja = ObterValor("NomeLoja", "AG3"),
                Endereco = ObterValor("Endereco", ""),
                Telefone = ObterValor("Telefone", ""),
                Cnpj = ObterValor("Cnpj", ""),
                EstoqueMinimoPadrao = int.Parse(ObterValor("EstoqueMinimoPadrao", "2")),
                PastaBackup = ObterValor("PastaBackup", ""),
                DiasManterBackup = int.Parse(ObterValor("DiasManterBackup", "30"))
            };
        }

        public void SalvarLojaConfig(LojaConfig config)
        {
            SalvarValor("NomeLoja", config.NomeLoja);
            SalvarValor("Endereco", config.Endereco);
            SalvarValor("Telefone", config.Telefone);
            SalvarValor("Cnpj", config.Cnpj);
            SalvarValor("EstoqueMinimoPadrao", config.EstoqueMinimoPadrao.ToString());
            SalvarValor("PastaBackup", config.PastaBackup ?? "");
            SalvarValor("DiasManterBackup", config.DiasManterBackup.ToString());
        }
    }
}
