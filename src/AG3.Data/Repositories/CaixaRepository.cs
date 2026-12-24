using System;
using System.Collections.Generic;
using AG3.Core.Models;

namespace AG3.Data.Repositories
{
    public class CaixaJaFechadoException : Exception
    {
        public CaixaJaFechadoException(DateTime data) : base($"O caixa do dia {data:dd/MM/yyyy} já foi fechado.") { }
    }

    public class CaixaRepository
    {
        public FechamentoCaixa ObterFechamento(DateTime data)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id, Data, QuantidadeVendas, TotalDinheiro, TotalPix, TotalDebito, TotalCredito, " +
                                   "FaturamentoTotal, CustoTotal, LucroBruto, FechadoEm, Observacoes " +
                                   "FROM FechamentoCaixa WHERE Data = @data";
                cmd.Parameters.AddWithValue("@data", data.ToString("yyyy-MM-dd"));
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new FechamentoCaixa
                    {
                        Id = r.GetInt32(0),
                        Data = DateTime.Parse(r.GetString(1)),
                        QuantidadeVendas = r.GetInt32(2),
                        TotalDinheiro = r.GetDecimal(3),
                        TotalPix = r.GetDecimal(4),
                        TotalDebito = r.GetDecimal(5),
                        TotalCredito = r.GetDecimal(6),
                        FaturamentoTotal = r.GetDecimal(7),
                        CustoTotal = r.GetDecimal(8),
                        LucroBruto = r.GetDecimal(9),
                        FechadoEm = DateTime.Parse(r.GetString(10)),
                        Observacoes = r.IsDBNull(11) ? null : r.GetString(11)
                    };
                }
            }
        }

        /// <summary>
        /// Soma as vendas (não canceladas) do dia por forma de pagamento. Serve tanto para
        /// a prévia do dia corrente quanto para montar o fechamento definitivo.
        /// </summary>
        public FechamentoCaixa CalcularResumoDoDia(DateTime data)
        {
            var resumo = new FechamentoCaixa { Data = data.Date };
            using (var conn = Database.AbrirConexao())
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*), COALESCE(SUM(ValorTotal),0), COALESCE(SUM(CustoTotal),0) " +
                                       "FROM Venda WHERE date(DataHora) = @data AND Cancelada = 0";
                    cmd.Parameters.AddWithValue("@data", data.ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        r.Read();
                        resumo.QuantidadeVendas = r.GetInt32(0);
                        resumo.FaturamentoTotal = r.GetDecimal(1);
                        resumo.CustoTotal = r.GetDecimal(2);
                        resumo.LucroBruto = resumo.FaturamentoTotal - resumo.CustoTotal;
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        "SELECT vp.FormaPagamento, COALESCE(SUM(vp.Valor),0) FROM VendaPagamento vp " +
                        "JOIN Venda v ON v.Id = vp.VendaId " +
                        "WHERE date(v.DataHora) = @data AND v.Cancelada = 0 " +
                        "GROUP BY vp.FormaPagamento";
                    cmd.Parameters.AddWithValue("@data", data.ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var forma = (FormaPagamento)Enum.Parse(typeof(FormaPagamento), r.GetString(0));
                            var valor = r.GetDecimal(1);
                            switch (forma)
                            {
                                case FormaPagamento.Dinheiro: resumo.TotalDinheiro = valor; break;
                                case FormaPagamento.Pix: resumo.TotalPix = valor; break;
                                case FormaPagamento.CartaoDebito: resumo.TotalDebito = valor; break;
                                case FormaPagamento.CartaoCredito: resumo.TotalCredito = valor; break;
                            }
                        }
                    }
                }
            }
            return resumo;
        }

        /// <summary>Mesmo cálculo de CalcularResumoDoDia, mas somando um intervalo de datas (relatórios por período).</summary>
        public FechamentoCaixa CalcularResumoPeriodo(DateTime inicio, DateTime fim)
        {
            var resumo = new FechamentoCaixa { Data = inicio.Date };
            using (var conn = Database.AbrirConexao())
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*), COALESCE(SUM(ValorTotal),0), COALESCE(SUM(CustoTotal),0) " +
                                       "FROM Venda WHERE date(DataHora) >= @inicio AND date(DataHora) <= @fim AND Cancelada = 0";
                    cmd.Parameters.AddWithValue("@inicio", inicio.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@fim", fim.ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        r.Read();
                        resumo.QuantidadeVendas = r.GetInt32(0);
                        resumo.FaturamentoTotal = r.GetDecimal(1);
                        resumo.CustoTotal = r.GetDecimal(2);
                        resumo.LucroBruto = resumo.FaturamentoTotal - resumo.CustoTotal;
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        "SELECT vp.FormaPagamento, COALESCE(SUM(vp.Valor),0) FROM VendaPagamento vp " +
                        "JOIN Venda v ON v.Id = vp.VendaId " +
                        "WHERE date(v.DataHora) >= @inicio AND date(v.DataHora) <= @fim AND v.Cancelada = 0 " +
                        "GROUP BY vp.FormaPagamento";
                    cmd.Parameters.AddWithValue("@inicio", inicio.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@fim", fim.ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var forma = (FormaPagamento)Enum.Parse(typeof(FormaPagamento), r.GetString(0));
                            var valor = r.GetDecimal(1);
                            switch (forma)
                            {
                                case FormaPagamento.Dinheiro: resumo.TotalDinheiro = valor; break;
                                case FormaPagamento.Pix: resumo.TotalPix = valor; break;
                                case FormaPagamento.CartaoDebito: resumo.TotalDebito = valor; break;
                                case FormaPagamento.CartaoCredito: resumo.TotalCredito = valor; break;
                            }
                        }
                    }
                }
            }
            return resumo;
        }

        /// <summary>
        /// Totais por forma de pagamento no período, separando o crédito por número de
        /// parcelas (à vista, 2x, 3x...). Usado no relatório de formas de pagamento.
        /// </summary>
        public List<(string Descricao, int Quantidade, decimal Total)> ResumoPagamentosPeriodo(DateTime inicio, DateTime fim)
        {
            var lista = new List<(string, int, decimal)>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT vp.FormaPagamento, vp.Parcelas, COUNT(*), COALESCE(SUM(vp.Valor),0) FROM VendaPagamento vp " +
                    "JOIN Venda v ON v.Id = vp.VendaId " +
                    "WHERE date(v.DataHora) >= @inicio AND date(v.DataHora) <= @fim AND v.Cancelada = 0 " +
                    "GROUP BY vp.FormaPagamento, vp.Parcelas ORDER BY vp.FormaPagamento, vp.Parcelas";
                cmd.Parameters.AddWithValue("@inicio", inicio.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@fim", fim.ToString("yyyy-MM-dd"));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var p = new VendaPagamento
                        {
                            FormaPagamento = (FormaPagamento)Enum.Parse(typeof(FormaPagamento), r.GetString(0)),
                            Parcelas = r.GetInt32(1)
                        };
                        lista.Add((p.DescricaoCompleta, r.GetInt32(2), r.GetDecimal(3)));
                    }
                }
            }
            return lista;
        }

        public List<(string Codigo, string Nome, int Quantidade, decimal Total)> TopProdutosVendidos(DateTime inicio, DateTime fim, int limite = 10)
        {
            var lista = new List<(string, string, int, decimal)>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT vi.CodigoProduto, vi.NomeProduto, SUM(vi.Quantidade), SUM(vi.Quantidade * vi.PrecoUnitario) " +
                    "FROM VendaItem vi JOIN Venda v ON v.Id = vi.VendaId " +
                    "WHERE date(v.DataHora) >= @inicio AND date(v.DataHora) <= @fim AND v.Cancelada = 0 " +
                    "GROUP BY vi.CodigoProduto, vi.NomeProduto ORDER BY SUM(vi.Quantidade) DESC LIMIT @limite";
                cmd.Parameters.AddWithValue("@inicio", inicio.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@fim", fim.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@limite", limite);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lista.Add((r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetDecimal(3)));
                }
            }
            return lista;
        }

        /// <summary>
        /// Reabre o caixa de um dia já fechado (apaga o fechamento salvo), para corrigir um
        /// fechamento feito por engano ou permitir continuar vendendo e fechar de novo depois.
        /// Não mexe nas vendas já registradas, só no "selo" de fechamento daquele dia.
        /// </summary>
        public void ReabrirCaixa(DateTime data)
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM FechamentoCaixa WHERE Data = @data";
                cmd.Parameters.AddWithValue("@data", data.ToString("yyyy-MM-dd"));
                cmd.ExecuteNonQuery();
            }
        }

        public FechamentoCaixa FecharCaixa(DateTime data, string observacoes)
        {
            if (ObterFechamento(data) != null)
                throw new CaixaJaFechadoException(data);

            var resumo = CalcularResumoDoDia(data);
            resumo.FechadoEm = DateTime.Now;
            resumo.Observacoes = observacoes;

            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "INSERT INTO FechamentoCaixa (Data, QuantidadeVendas, TotalDinheiro, TotalPix, TotalDebito, TotalCredito, " +
                    "FaturamentoTotal, CustoTotal, LucroBruto, FechadoEm, Observacoes) " +
                    "VALUES (@data, @qtd, @dinheiro, @pix, @debito, @credito, @faturamento, @custo, @lucro, @fechadoEm, @obs); " +
                    "SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@data", data.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@qtd", resumo.QuantidadeVendas);
                cmd.Parameters.AddWithValue("@dinheiro", resumo.TotalDinheiro);
                cmd.Parameters.AddWithValue("@pix", resumo.TotalPix);
                cmd.Parameters.AddWithValue("@debito", resumo.TotalDebito);
                cmd.Parameters.AddWithValue("@credito", resumo.TotalCredito);
                cmd.Parameters.AddWithValue("@faturamento", resumo.FaturamentoTotal);
                cmd.Parameters.AddWithValue("@custo", resumo.CustoTotal);
                cmd.Parameters.AddWithValue("@lucro", resumo.LucroBruto);
                cmd.Parameters.AddWithValue("@fechadoEm", resumo.FechadoEm.ToString("o"));
                cmd.Parameters.AddWithValue("@obs", (object)observacoes ?? DBNull.Value);
                resumo.Id = (int)(long)cmd.ExecuteScalar();
            }
            return resumo;
        }

        public List<FechamentoCaixa> ListarHistorico(DateTime inicio, DateTime fim)
        {
            var lista = new List<FechamentoCaixa>();
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id, Data, QuantidadeVendas, TotalDinheiro, TotalPix, TotalDebito, TotalCredito, " +
                                   "FaturamentoTotal, CustoTotal, LucroBruto, FechadoEm, Observacoes " +
                                   "FROM FechamentoCaixa WHERE Data >= @inicio AND Data <= @fim ORDER BY Data DESC";
                cmd.Parameters.AddWithValue("@inicio", inicio.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@fim", fim.ToString("yyyy-MM-dd"));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        lista.Add(new FechamentoCaixa
                        {
                            Id = r.GetInt32(0),
                            Data = DateTime.Parse(r.GetString(1)),
                            QuantidadeVendas = r.GetInt32(2),
                            TotalDinheiro = r.GetDecimal(3),
                            TotalPix = r.GetDecimal(4),
                            TotalDebito = r.GetDecimal(5),
                            TotalCredito = r.GetDecimal(6),
                            FaturamentoTotal = r.GetDecimal(7),
                            CustoTotal = r.GetDecimal(8),
                            LucroBruto = r.GetDecimal(9),
                            FechadoEm = DateTime.Parse(r.GetString(10)),
                            Observacoes = r.IsDBNull(11) ? null : r.GetString(11)
                        });
                    }
                }
            }
            return lista;
        }
    }
}
