using System;
using System.Collections.Generic;
using System.Data.SQLite;
using AG3.Core.Models;

namespace AG3.Data.Repositories
{
    public class ProdutoRepository
    {
        private const string SelectBase =
            "SELECT p.Id, p.ModeloId, p.Codigo, p.Tamanho, p.Cor, p.Nome, p.PrecoCusto, p.PrecoVenda, " +
            "       p.QuantidadeEstoque, p.EstoqueMinimo, p.Ativo, p.CriadoEm, p.AtualizadoEm, " +
            "       mo.Nome, c.Nome, ma.Nome " +
            "FROM Produto p " +
            "JOIN Modelo mo ON mo.Id = p.ModeloId " +
            "JOIN Categoria c ON c.Id = mo.CategoriaId " +
            "JOIN Marca ma ON ma.Id = c.MarcaId ";

        private static Produto Ler(SQLiteDataReader r)
        {
            return new Produto
            {
                Id = r.GetInt32(0),
                ModeloId = r.GetInt32(1),
                Codigo = r.GetString(2),
                Tamanho = r.GetString(3),
                Cor = r.IsDBNull(4) ? null : r.GetString(4),
                Nome = r.GetString(5),
                PrecoCusto = r.GetDecimal(6),
                PrecoVenda = r.GetDecimal(7),
                QuantidadeEstoque = r.GetInt32(8),
                EstoqueMinimo = r.GetInt32(9),
                Ativo = r.GetInt32(10) == 1,
                CriadoEm = DateTime.Parse(r.GetString(11)),
                AtualizadoEm = DateTime.Parse(r.GetString(12)),
                ModeloNome = r.GetString(13),
                CategoriaNome = r.GetString(14),
                MarcaNome = r.GetString(15)
            };
        }

        public List<Produto> Listar(string termoBusca = null, int? marcaId = null, int? categoriaId = null,
            int? modeloId = null, bool somenteAtivos = true, bool somenteEstoqueBaixo = false)
        {
            var lista = new List<Produto>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                var where = new List<string>();
                if (somenteAtivos) where.Add("p.Ativo = 1");
                if (!string.IsNullOrWhiteSpace(termoBusca))
                {
                    where.Add("(p.Codigo LIKE @termo OR p.Nome LIKE @termo)");
                    cmd.Parameters.AddWithValue("@termo", "%" + termoBusca + "%");
                }
                if (marcaId.HasValue) { where.Add("ma.Id = @marcaId"); cmd.Parameters.AddWithValue("@marcaId", marcaId.Value); }
                if (categoriaId.HasValue) { where.Add("c.Id = @categoriaId"); cmd.Parameters.AddWithValue("@categoriaId", categoriaId.Value); }
                if (modeloId.HasValue) { where.Add("mo.Id = @modeloId"); cmd.Parameters.AddWithValue("@modeloId", modeloId.Value); }
                if (somenteEstoqueBaixo) where.Add("p.QuantidadeEstoque <= p.EstoqueMinimo");

                cmd.CommandText = SelectBase +
                                   (where.Count > 0 ? "WHERE " + string.Join(" AND ", where) + " " : "") +
                                   "ORDER BY ma.Codigo, c.Codigo, mo.Codigo, p.Tamanho";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) lista.Add(Ler(r));
                }
            }
            return lista;
        }

        public Produto ObterPorId(int id)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = SelectBase + "WHERE p.Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using (var r = cmd.ExecuteReader())
                {
                    return r.Read() ? Ler(r) : null;
                }
            }
        }

        public Produto ObterPorCodigo(string codigo)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = SelectBase + "WHERE p.Codigo = @codigo";
                cmd.Parameters.AddWithValue("@codigo", codigo);
                using (var r = cmd.ExecuteReader())
                {
                    return r.Read() ? Ler(r) : null;
                }
            }
        }

        public bool ExisteTamanhoCor(int modeloId, string tamanho, string cor)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM Produto WHERE ModeloId = @modeloId AND Tamanho = @tamanho AND " +
                                   (cor == null ? "Cor IS NULL" : "Cor = @cor");
                cmd.Parameters.AddWithValue("@modeloId", modeloId);
                cmd.Parameters.AddWithValue("@tamanho", tamanho);
                if (cor != null) cmd.Parameters.AddWithValue("@cor", cor);
                return (long)cmd.ExecuteScalar() > 0;
            }
        }

        public Produto Inserir(Produto produto, string codigo)
        {
            var agora = DateTime.Now;
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "INSERT INTO Produto (ModeloId, Codigo, Tamanho, Cor, Nome, PrecoCusto, PrecoVenda, " +
                    "QuantidadeEstoque, EstoqueMinimo, Ativo, CriadoEm, AtualizadoEm) " +
                    "VALUES (@modeloId, @codigo, @tamanho, @cor, @nome, @precoCusto, @precoVenda, " +
                    "@quantidade, @estoqueMinimo, 1, @criadoEm, @atualizadoEm); " +
                    "SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@modeloId", produto.ModeloId);
                cmd.Parameters.AddWithValue("@codigo", codigo);
                cmd.Parameters.AddWithValue("@tamanho", produto.Tamanho);
                cmd.Parameters.AddWithValue("@cor", (object)produto.Cor ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@nome", produto.Nome);
                cmd.Parameters.AddWithValue("@precoCusto", produto.PrecoCusto);
                cmd.Parameters.AddWithValue("@precoVenda", produto.PrecoVenda);
                cmd.Parameters.AddWithValue("@quantidade", produto.QuantidadeEstoque);
                cmd.Parameters.AddWithValue("@estoqueMinimo", produto.EstoqueMinimo);
                cmd.Parameters.AddWithValue("@criadoEm", agora.ToString("o"));
                cmd.Parameters.AddWithValue("@atualizadoEm", agora.ToString("o"));
                var id = (long)cmd.ExecuteScalar();
                return ObterPorId((int)id);
            }
        }

        public void Atualizar(Produto produto)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "UPDATE Produto SET Nome = @nome, Cor = @cor, PrecoCusto = @precoCusto, PrecoVenda = @precoVenda, " +
                    "EstoqueMinimo = @estoqueMinimo, Ativo = @ativo, AtualizadoEm = @atualizadoEm WHERE Id = @id";
                cmd.Parameters.AddWithValue("@nome", produto.Nome);
                cmd.Parameters.AddWithValue("@cor", (object)produto.Cor ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@precoCusto", produto.PrecoCusto);
                cmd.Parameters.AddWithValue("@precoVenda", produto.PrecoVenda);
                cmd.Parameters.AddWithValue("@estoqueMinimo", produto.EstoqueMinimo);
                cmd.Parameters.AddWithValue("@ativo", produto.Ativo ? 1 : 0);
                cmd.Parameters.AddWithValue("@atualizadoEm", DateTime.Now.ToString("o"));
                cmd.Parameters.AddWithValue("@id", produto.Id);
                cmd.ExecuteNonQuery();
            }
        }

        public void AjustarEstoque(int produtoId, int novaQuantidade)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Produto SET QuantidadeEstoque = @quantidade, AtualizadoEm = @atualizadoEm WHERE Id = @id";
                cmd.Parameters.AddWithValue("@quantidade", novaQuantidade);
                cmd.Parameters.AddWithValue("@atualizadoEm", DateTime.Now.ToString("o"));
                cmd.Parameters.AddWithValue("@id", produtoId);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
