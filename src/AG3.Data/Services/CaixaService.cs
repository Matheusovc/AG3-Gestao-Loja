using System;
using System.Collections.Generic;
using AG3.Core.Models;
using AG3.Data.Repositories;

namespace AG3.Data.Services
{
    public class CaixaService
    {
        private readonly CaixaRepository _caixa = new CaixaRepository();

        public FechamentoCaixa ResumoDoDia(DateTime data) => _caixa.CalcularResumoDoDia(data);

        public bool CaixaJaFechado(DateTime data) => _caixa.ObterFechamento(data) != null;

        public FechamentoCaixa ObterFechamento(DateTime data) => _caixa.ObterFechamento(data);

        public FechamentoCaixa FecharCaixa(DateTime data, string observacoes = null) => _caixa.FecharCaixa(data, observacoes);

        public void ReabrirCaixa(DateTime data) => _caixa.ReabrirCaixa(data);

        public List<FechamentoCaixa> Historico(DateTime inicio, DateTime fim) => _caixa.ListarHistorico(inicio, fim);

        public FechamentoCaixa ResumoPeriodo(DateTime inicio, DateTime fim) => _caixa.CalcularResumoPeriodo(inicio, fim);

        public List<(string Codigo, string Nome, int Quantidade, decimal Total)> TopProdutos(DateTime inicio, DateTime fim, int limite = 10)
            => _caixa.TopProdutosVendidos(inicio, fim, limite);

        public List<(string Descricao, int Quantidade, decimal Total)> ResumoPagamentos(DateTime inicio, DateTime fim)
            => _caixa.ResumoPagamentosPeriodo(inicio, fim);
    }
}
