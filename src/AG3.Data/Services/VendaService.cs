using System;
using System.Collections.Generic;
using System.Linq;
using AG3.Core.Models;
using AG3.Data.Repositories;

namespace AG3.Data.Services
{
    public class PagamentoDivergenteException : Exception
    {
        public PagamentoDivergenteException(decimal total, decimal pago)
            : base($"O total pago (R$ {pago:0.00}) não corresponde ao total da venda (R$ {total:0.00}).")
        {
        }
    }

    public class VendaVaziaException : Exception
    {
        public VendaVaziaException() : base("Adicione ao menos um produto à venda.") { }
    }

    public class VendaService
    {
        private readonly ProdutoRepository _produtos = new ProdutoRepository();
        private readonly VendaRepository _vendas = new VendaRepository();

        public List<Produto> BuscarProdutos(string termo) => _produtos.Listar(termoBusca: termo);

        public Produto ObterProduto(string codigoOuId)
        {
            if (int.TryParse(codigoOuId, out var id))
            {
                var porId = _produtos.ObterPorId(id);
                if (porId != null) return porId;
            }
            return _produtos.ObterPorCodigo(codigoOuId);
        }

        /// <summary>
        /// Finaliza a venda: confere que a soma dos pagamentos bate com o total (com
        /// tolerância de 1 centavo para arredondamento) e grava tudo via VendaRepository.
        /// </summary>
        public Venda FinalizarVenda(Venda venda)
        {
            if (venda.Itens.Count == 0)
                throw new VendaVaziaException();

            venda.ValorTotal = venda.Itens.Sum(i => i.Subtotal);
            venda.CustoTotal = venda.Itens.Sum(i => i.SubtotalCusto);

            var totalPago = venda.Pagamentos.Sum(p => p.Valor);
            if (Math.Abs(totalPago - venda.ValorTotal) > 0.01m)
                throw new PagamentoDivergenteException(venda.ValorTotal, totalPago);

            return _vendas.RegistrarVenda(venda);
        }

        public Venda ObterVenda(int id) => _vendas.ObterPorId(id);

        public List<Venda> ListarPorPeriodo(DateTime inicio, DateTime fim) => _vendas.ListarPorPeriodo(inicio, fim);

        public List<Venda> ListarDoDia(DateTime data) => _vendas.ListarPorPeriodo(data.Date, data.Date.AddDays(1));
    }
}
