using System;
using System.Collections.Generic;
using System.Data.SQLite;
using AG3.Core.Models;

namespace AG3.Data.Repositories
{
    public class EstoqueInsuficienteException : Exception
    {
        public EstoqueInsuficienteException(string produtoNome, int disponivel, int solicitado)
            : base($"Estoque insuficiente para \"{produtoNome}\": disponível {disponivel}, solicitado {solicitado}.")
        {
        }
    }

    public class VendaRepository
    {
        /// <summary>
        /// Grava a venda, os itens e os pagamentos numa única transação, e dá baixa no
        /// estoque de cada produto. Revalida o estoque disponível dentro da transação
        /// (não confia só na validação feita na tela) para nunca deixar estoque negativo.
        /// </summary>
        public Venda RegistrarVenda(Venda venda)
        {
            using (var conn = Database.AbrirConexao())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    int proximoNumero = ProximoNumeroVenda(conn);
                    venda.NumeroVenda = proximoNumero;
                    venda.DataHora = DateTime.Now;

                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText =
                            "INSERT INTO Venda (NumeroVenda, DataHora, ClienteNome, ValorTotal, CustoTotal, Cancelada) " +
                            "VALUES (@numero, @dataHora, @cliente, @valorTotal, @custoTotal, 0); " +
                            "SELECT last_insert_rowid();";
                        cmd.Parameters.AddWithValue("@numero", venda.NumeroVenda);
                        cmd.Parameters.AddWithValue("@dataHora", venda.DataHora.ToString("o"));
                        cmd.Parameters.AddWithValue("@cliente", (object)venda.ClienteNome ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@valorTotal", venda.ValorTotal);
                        cmd.Parameters.AddWithValue("@custoTotal", venda.CustoTotal);
                        venda.Id = (int)(long)cmd.ExecuteScalar();
                    }

                    foreach (var item in venda.Itens)
                    {
                        // Itens "sem cadastro" (ProdutoId nulo) não têm estoque para validar
                        // nem baixar — apenas são registrados. Itens de catálogo seguem a
                        // regra normal: revalida o estoque e dá baixa.
                        if (item.ProdutoId.HasValue)
                        {
                            int estoqueAtual;
                            using (var cmd = conn.CreateCommand())
                            {
                                cmd.Transaction = tx;
                                cmd.CommandText = "SELECT QuantidadeEstoque FROM Produto WHERE Id = @id";
                                cmd.Parameters.AddWithValue("@id", item.ProdutoId.Value);
                                estoqueAtual = Convert.ToInt32(cmd.ExecuteScalar());
                            }
                            if (estoqueAtual < item.Quantidade)
                                throw new EstoqueInsuficienteException(item.NomeProduto, estoqueAtual, item.Quantidade);
                        }

                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.Transaction = tx;
                            cmd.CommandText =
                                "INSERT INTO VendaItem (VendaId, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario) " +
                                "VALUES (@vendaId, @produtoId, @codigo, @nome, @quantidade, @precoUnitario, @precoCustoUnitario)";
                            cmd.Parameters.AddWithValue("@vendaId", venda.Id);
                            cmd.Parameters.AddWithValue("@produtoId", (object)item.ProdutoId ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@codigo", item.CodigoProduto);
                            cmd.Parameters.AddWithValue("@nome", item.NomeProduto);
                            cmd.Parameters.AddWithValue("@quantidade", item.Quantidade);
                            cmd.Parameters.AddWithValue("@precoUnitario", item.PrecoUnitario);
                            cmd.Parameters.AddWithValue("@precoCustoUnitario", item.PrecoCustoUnitario);
                            cmd.ExecuteNonQuery();
                        }

                        if (item.ProdutoId.HasValue)
                        {
                            using (var cmd = conn.CreateCommand())
                            {
                                cmd.Transaction = tx;
                                cmd.CommandText = "UPDATE Produto SET QuantidadeEstoque = QuantidadeEstoque - @quantidade, AtualizadoEm = @agora WHERE Id = @id";
                                cmd.Parameters.AddWithValue("@quantidade", item.Quantidade);
                                cmd.Parameters.AddWithValue("@agora", DateTime.Now.ToString("o"));
                                cmd.Parameters.AddWithValue("@id", item.ProdutoId.Value);
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }

                    foreach (var pagamento in venda.Pagamentos)
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.Transaction = tx;
                            cmd.CommandText =
                                "INSERT INTO VendaPagamento (VendaId, FormaPagamento, Valor) VALUES (@vendaId, @forma, @valor)";
                            cmd.Parameters.AddWithValue("@vendaId", venda.Id);
                            cmd.Parameters.AddWithValue("@forma", pagamento.FormaPagamento.ToString());
                            cmd.Parameters.AddWithValue("@valor", pagamento.Valor);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    tx.Commit();
                    return venda;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        private int ProximoNumeroVenda(SQLiteConnection conn)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COALESCE(MAX(NumeroVenda), 0) + 1 FROM Venda";
                return (int)(long)cmd.ExecuteScalar();
            }
        }

        public Venda ObterPorId(int id)
        {
            Venda venda = null;
            using (var conn = Database.AbrirConexao())
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT Id, NumeroVenda, DataHora, ClienteNome, ValorTotal, CustoTotal, Cancelada FROM Venda WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        venda = new Venda
                        {
                            Id = r.GetInt32(0),
                            NumeroVenda = r.GetInt32(1),
                            DataHora = DateTime.Parse(r.GetString(2)),
                            ClienteNome = r.IsDBNull(3) ? null : r.GetString(3),
                            ValorTotal = r.GetDecimal(4),
                            CustoTotal = r.GetDecimal(5),
                            Cancelada = r.GetInt32(6) == 1
                        };
                    }
                }
                CarregarItensEPagamentos(conn, venda);
            }
            return venda;
        }

        public List<Venda> ListarPorPeriodo(DateTime inicio, DateTime fim)
        {
            var lista = new List<Venda>();
            using (var conn = Database.AbrirConexao())
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT Id, NumeroVenda, DataHora, ClienteNome, ValorTotal, CustoTotal, Cancelada " +
                                       "FROM Venda WHERE DataHora >= @inicio AND DataHora < @fim ORDER BY DataHora DESC";
                    cmd.Parameters.AddWithValue("@inicio", inicio.ToString("o"));
                    cmd.Parameters.AddWithValue("@fim", fim.ToString("o"));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            lista.Add(new Venda
                            {
                                Id = r.GetInt32(0),
                                NumeroVenda = r.GetInt32(1),
                                DataHora = DateTime.Parse(r.GetString(2)),
                                ClienteNome = r.IsDBNull(3) ? null : r.GetString(3),
                                ValorTotal = r.GetDecimal(4),
                                CustoTotal = r.GetDecimal(5),
                                Cancelada = r.GetInt32(6) == 1
                            });
                        }
                    }
                }
                foreach (var venda in lista)
                    CarregarItensEPagamentos(conn, venda);
            }
            return lista;
        }

        private void CarregarItensEPagamentos(SQLiteConnection conn, Venda venda)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario " +
                                   "FROM VendaItem WHERE VendaId = @vendaId";
                cmd.Parameters.AddWithValue("@vendaId", venda.Id);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        venda.Itens.Add(new VendaItem
                        {
                            Id = r.GetInt32(0),
                            VendaId = venda.Id,
                            ProdutoId = r.IsDBNull(1) ? (int?)null : r.GetInt32(1),
                            CodigoProduto = r.GetString(2),
                            NomeProduto = r.GetString(3),
                            Quantidade = r.GetInt32(4),
                            PrecoUnitario = r.GetDecimal(5),
                            PrecoCustoUnitario = r.GetDecimal(6)
                        });
                    }
                }
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id, FormaPagamento, Valor FROM VendaPagamento WHERE VendaId = @vendaId";
                cmd.Parameters.AddWithValue("@vendaId", venda.Id);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        venda.Pagamentos.Add(new VendaPagamento
                        {
                            Id = r.GetInt32(0),
                            VendaId = venda.Id,
                            FormaPagamento = (FormaPagamento)Enum.Parse(typeof(FormaPagamento), r.GetString(1)),
                            Valor = r.GetDecimal(2)
                        });
                    }
                }
            }
        }
    }
}
