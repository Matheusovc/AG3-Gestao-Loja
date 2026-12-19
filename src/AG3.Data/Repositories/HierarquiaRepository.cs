using System;
using System.Collections.Generic;
using System.Data.SQLite;
using AG3.Core.Models;

namespace AG3.Data.Repositories
{
    /// <summary>Lançada ao tentar excluir uma marca/categoria/modelo que já tem itens abaixo dela cadastrados.</summary>
    public class ItemEmUsoException : Exception
    {
        public ItemEmUsoException(string mensagem) : base(mensagem) { }
    }

    public class HierarquiaRepository
    {
        public List<Marca> ListarMarcas(bool somenteAtivas = true)
        {
            var lista = new List<Marca>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id, Codigo, Nome, Ativo FROM Marca" +
                                   (somenteAtivas ? " WHERE Ativo = 1" : "") +
                                   " ORDER BY Codigo";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new Marca
                        {
                            Id = r.GetInt32(0),
                            Codigo = r.GetInt32(1),
                            Nome = r.GetString(2),
                            Ativo = r.GetInt32(3) == 1
                        });
                    }
                }
            }
            return lista;
        }

        public Marca CriarMarca(string nome)
        {
            using (var conn = Database.AbrirConexao())
            {
                int proximoCodigo = ProximoCodigo(conn, "Marca", null);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "INSERT INTO Marca (Codigo, Nome, Ativo) VALUES (@codigo, @nome, 1); " +
                                       "SELECT last_insert_rowid();";
                    cmd.Parameters.AddWithValue("@codigo", proximoCodigo);
                    cmd.Parameters.AddWithValue("@nome", nome);
                    var id = (long)cmd.ExecuteScalar();
                    return new Marca { Id = (int)id, Codigo = proximoCodigo, Nome = nome, Ativo = true };
                }
            }
        }

        public void RenomearMarca(int id, string novoNome)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Marca SET Nome = @nome WHERE Id = @id";
                cmd.Parameters.AddWithValue("@nome", novoNome);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public void ExcluirMarca(int id)
        {
            using (var conn = Database.AbrirConexao())
            {
                if (Contar(conn, "Categoria", "MarcaId", id) > 0)
                    throw new ItemEmUsoException("Esta marca já tem categorias cadastradas. Exclua as categorias dela primeiro, ou apenas corrija o nome.");

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Marca WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public List<Categoria> ListarCategorias(int marcaId, bool somenteAtivas = true)
        {
            var lista = new List<Categoria>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT c.Id, c.MarcaId, c.Codigo, c.Nome, c.Ativo, m.Nome " +
                                   "FROM Categoria c JOIN Marca m ON m.Id = c.MarcaId " +
                                   "WHERE c.MarcaId = @marcaId" + (somenteAtivas ? " AND c.Ativo = 1" : "") +
                                   " ORDER BY c.Codigo";
                cmd.Parameters.AddWithValue("@marcaId", marcaId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new Categoria
                        {
                            Id = r.GetInt32(0),
                            MarcaId = r.GetInt32(1),
                            Codigo = r.GetInt32(2),
                            Nome = r.GetString(3),
                            Ativo = r.GetInt32(4) == 1,
                            MarcaNome = r.GetString(5)
                        });
                    }
                }
            }
            return lista;
        }

        public Categoria CriarCategoria(int marcaId, string nome)
        {
            using (var conn = Database.AbrirConexao())
            {
                int proximoCodigo = ProximoCodigo(conn, "Categoria", ("MarcaId", marcaId));
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "INSERT INTO Categoria (MarcaId, Codigo, Nome, Ativo) VALUES (@marcaId, @codigo, @nome, 1); " +
                                       "SELECT last_insert_rowid();";
                    cmd.Parameters.AddWithValue("@marcaId", marcaId);
                    cmd.Parameters.AddWithValue("@codigo", proximoCodigo);
                    cmd.Parameters.AddWithValue("@nome", nome);
                    var id = (long)cmd.ExecuteScalar();
                    return new Categoria { Id = (int)id, MarcaId = marcaId, Codigo = proximoCodigo, Nome = nome, Ativo = true };
                }
            }
        }

        public void RenomearCategoria(int id, string novoNome)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Categoria SET Nome = @nome WHERE Id = @id";
                cmd.Parameters.AddWithValue("@nome", novoNome);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public void ExcluirCategoria(int id)
        {
            using (var conn = Database.AbrirConexao())
            {
                if (Contar(conn, "Modelo", "CategoriaId", id) > 0)
                    throw new ItemEmUsoException("Esta categoria já tem modelos cadastrados. Exclua os modelos dela primeiro, ou apenas corrija o nome.");

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Categoria WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public List<Modelo> ListarModelos(int categoriaId, bool somenteAtivos = true)
        {
            var lista = new List<Modelo>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT mo.Id, mo.CategoriaId, mo.Codigo, mo.Nome, mo.Ativo, c.Nome, ma.Nome " +
                                   "FROM Modelo mo JOIN Categoria c ON c.Id = mo.CategoriaId JOIN Marca ma ON ma.Id = c.MarcaId " +
                                   "WHERE mo.CategoriaId = @categoriaId" + (somenteAtivos ? " AND mo.Ativo = 1" : "") +
                                   " ORDER BY mo.Codigo";
                cmd.Parameters.AddWithValue("@categoriaId", categoriaId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new Modelo
                        {
                            Id = r.GetInt32(0),
                            CategoriaId = r.GetInt32(1),
                            Codigo = r.GetInt32(2),
                            Nome = r.GetString(3),
                            Ativo = r.GetInt32(4) == 1,
                            CategoriaNome = r.GetString(5),
                            MarcaNome = r.GetString(6)
                        });
                    }
                }
            }
            return lista;
        }

        public Modelo CriarModelo(int categoriaId, string nome)
        {
            using (var conn = Database.AbrirConexao())
            {
                int proximoCodigo = ProximoCodigo(conn, "Modelo", ("CategoriaId", categoriaId));
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "INSERT INTO Modelo (CategoriaId, Codigo, Nome, Ativo) VALUES (@categoriaId, @codigo, @nome, 1); " +
                                       "SELECT last_insert_rowid();";
                    cmd.Parameters.AddWithValue("@categoriaId", categoriaId);
                    cmd.Parameters.AddWithValue("@codigo", proximoCodigo);
                    cmd.Parameters.AddWithValue("@nome", nome);
                    var id = (long)cmd.ExecuteScalar();
                    return new Modelo { Id = (int)id, CategoriaId = categoriaId, Codigo = proximoCodigo, Nome = nome, Ativo = true };
                }
            }
        }

        public void RenomearModelo(int id, string novoNome)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Modelo SET Nome = @nome WHERE Id = @id";
                cmd.Parameters.AddWithValue("@nome", novoNome);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public void ExcluirModelo(int id)
        {
            using (var conn = Database.AbrirConexao())
            {
                if (Contar(conn, "Produto", "ModeloId", id) > 0)
                    throw new ItemEmUsoException("Este modelo já tem produtos cadastrados. Exclua (ou inative) os produtos dele primeiro, ou apenas corrija o nome.");

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Modelo WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public Modelo ObterModeloComCaminho(int modeloId)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT mo.Id, mo.CategoriaId, mo.Codigo, mo.Nome, mo.Ativo, c.Nome, ma.Nome " +
                                   "FROM Modelo mo JOIN Categoria c ON c.Id = mo.CategoriaId JOIN Marca ma ON ma.Id = c.MarcaId " +
                                   "WHERE mo.Id = @id";
                cmd.Parameters.AddWithValue("@id", modeloId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new Modelo
                    {
                        Id = r.GetInt32(0),
                        CategoriaId = r.GetInt32(1),
                        Codigo = r.GetInt32(2),
                        Nome = r.GetString(3),
                        Ativo = r.GetInt32(4) == 1,
                        CategoriaNome = r.GetString(5),
                        MarcaNome = r.GetString(6)
                    };
                }
            }
        }

        /// <summary>
        /// Monta o código hierárquico completo de um modelo (ex.: "1.2.3") a partir dos
        /// códigos de marca/categoria/modelo, sem depender de casamento por nome.
        /// </summary>
        public string ObterCodigoHierarquia(int modeloId)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT ma.Codigo, c.Codigo, mo.Codigo " +
                    "FROM Modelo mo JOIN Categoria c ON c.Id = mo.CategoriaId JOIN Marca ma ON ma.Id = c.MarcaId " +
                    "WHERE mo.Id = @id";
                cmd.Parameters.AddWithValue("@id", modeloId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return $"{r.GetInt32(0)}.{r.GetInt32(1)}.{r.GetInt32(2)}";
                }
            }
        }

        private long Contar(SQLiteConnection conn, string tabela, string colunaFiltro, int valorFiltro)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"SELECT COUNT(*) FROM {tabela} WHERE {colunaFiltro} = @valor";
                cmd.Parameters.AddWithValue("@valor", valorFiltro);
                return (long)cmd.ExecuteScalar();
            }
        }

        private int ProximoCodigo(SQLiteConnection conn, string tabela, (string coluna, int valor)? filtro)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"SELECT COALESCE(MAX(Codigo), 0) + 1 FROM {tabela}" +
                                   (filtro.HasValue ? $" WHERE {filtro.Value.coluna} = @filtroValor" : "");
                if (filtro.HasValue)
                    cmd.Parameters.AddWithValue("@filtroValor", filtro.Value.valor);
                return (int)(long)cmd.ExecuteScalar();
            }
        }
    }
}
