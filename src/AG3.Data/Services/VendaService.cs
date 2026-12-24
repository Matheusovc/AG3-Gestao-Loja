using System;
using System.Collections.Generic;
using System.Globalization;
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

    /// <summary>Dado inválido informado pelo usuário (mensagem pronta para exibir).</summary>
    public class ValidacaoVendaException : Exception
    {
        public ValidacaoVendaException(string mensagem) : base(mensagem) { }
    }

    public class CaixaFechadoException : Exception
    {
        public CaixaFechadoException(DateTime data)
            : base($"O caixa do dia {data:dd/MM/yyyy} já foi fechado, então as vendas desse dia estão travadas.\n\n" +
                   "Para corrigir esta venda, vá em \"Fechamento de Caixa\", escolha essa data, clique em " +
                   "\"Reabrir caixa deste dia\", faça a correção e depois feche o caixa novamente.")
        {
        }
    }

    public class VendaService
    {
        public const decimal PrecoMaximo = 999999m;
        public const int TamanhoMaximoNome = 150;

        private readonly ProdutoRepository _produtos = new ProdutoRepository();
        private readonly VendaRepository _vendas = new VendaRepository();
        private readonly CaixaRepository _caixa = new CaixaRepository();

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

            ValidarPagamentos(venda.Pagamentos);

            venda.ValorTotal = venda.Itens.Sum(i => i.Subtotal);
            venda.CustoTotal = venda.Itens.Sum(i => i.SubtotalCusto);

            var totalPago = venda.Pagamentos.Sum(p => p.Valor);
            if (Math.Abs(totalPago - venda.ValorTotal) > 0.01m)
                throw new PagamentoDivergenteException(venda.ValorTotal, totalPago);

            return _vendas.RegistrarVenda(venda);
        }

        /// <summary>
        /// Corrige o nome e/ou o preço de itens de uma venda já registrada, junto com os
        /// pagamentos (que precisam continuar batendo com o novo total).
        ///
        /// Regras para preservar a integridade financeira:
        /// - Vendas de um dia com caixa já FECHADO não podem ser editadas (o fechamento é
        ///   um retrato daquele dia); é preciso reabrir o caixa do dia antes.
        /// - Quantidade, produto e custo não mudam, então o estoque não é tocado.
        /// - Tudo é gravado numa única transação, com registro de auditoria do que mudou.
        /// </summary>
        public Venda EditarVenda(int vendaId, IList<AlteracaoItemVenda> alteracoes, IList<VendaPagamento> novosPagamentos)
        {
            var venda = _vendas.ObterPorId(vendaId)
                        ?? throw new ValidacaoVendaException("Venda não encontrada.");

            if (venda.Cancelada)
                throw new ValidacaoVendaException("Esta venda está cancelada e não pode ser editada.");

            if (_caixa.ObterFechamento(venda.DataHora.Date) != null)
                throw new CaixaFechadoException(venda.DataHora.Date);

            alteracoes = alteracoes ?? new List<AlteracaoItemVenda>();
            var itensPorId = venda.Itens.ToDictionary(i => i.Id);
            var mudancas = new List<string>();

            foreach (var a in alteracoes)
            {
                if (!itensPorId.TryGetValue(a.VendaItemId, out var item))
                    throw new ValidacaoVendaException("Um dos itens informados não pertence a esta venda.");

                a.NovoNome = (a.NovoNome ?? "").Trim();
                if (a.NovoNome.Length == 0)
                    throw new ValidacaoVendaException("O nome do produto não pode ficar vazio.");
                if (a.NovoNome.Length > TamanhoMaximoNome)
                    throw new ValidacaoVendaException($"O nome do produto pode ter no máximo {TamanhoMaximoNome} caracteres.");
                if (a.NovoPrecoUnitario <= 0)
                    throw new ValidacaoVendaException($"O preço de \"{a.NovoNome}\" precisa ser maior que zero.");
                if (a.NovoPrecoUnitario > PrecoMaximo)
                    throw new ValidacaoVendaException($"O preço de \"{a.NovoNome}\" é alto demais (máximo R$ {PrecoMaximo:N2}).");
                a.NovoPrecoUnitario = Math.Round(a.NovoPrecoUnitario, 2);

                if (a.NovoNome != item.NomeProduto)
                    mudancas.Add($"Item {item.Id}: nome \"{item.NomeProduto}\" → \"{a.NovoNome}\"");
                if (a.NovoPrecoUnitario != item.PrecoUnitario)
                    mudancas.Add($"Item {item.Id} ({a.NovoNome}): preço R$ {Fmt(item.PrecoUnitario)} → R$ {Fmt(a.NovoPrecoUnitario)}");

                item.NomeProduto = a.NovoNome;
                item.PrecoUnitario = a.NovoPrecoUnitario;
            }

            ValidarPagamentos(novosPagamentos);

            decimal totalAntigo = venda.ValorTotal;
            decimal novoTotal = venda.Itens.Sum(i => i.Subtotal);
            decimal totalPago = novosPagamentos.Sum(p => p.Valor);
            if (Math.Abs(totalPago - novoTotal) > 0.01m)
                throw new PagamentoDivergenteException(novoTotal, totalPago);

            string pagamentosAntigos = DescreverPagamentos(venda.Pagamentos);
            string pagamentosNovos = DescreverPagamentos(novosPagamentos);
            if (pagamentosAntigos != pagamentosNovos)
                mudancas.Add($"Pagamento: {pagamentosAntigos} → {pagamentosNovos}");
            if (totalAntigo != novoTotal)
                mudancas.Add($"Total: R$ {Fmt(totalAntigo)} → R$ {Fmt(novoTotal)}");

            if (mudancas.Count == 0)
                throw new ValidacaoVendaException("Nenhuma alteração foi feita.");

            _vendas.AplicarEdicao(vendaId, alteracoes, novosPagamentos, novoTotal, string.Join("; ", mudancas));
            return _vendas.ObterPorId(vendaId);
        }

        private static void ValidarPagamentos(IList<VendaPagamento> pagamentos)
        {
            if (pagamentos == null || pagamentos.Count == 0)
                throw new ValidacaoVendaException("Informe ao menos uma forma de pagamento.");
            foreach (var p in pagamentos)
            {
                if (p.Valor <= 0)
                    throw new ValidacaoVendaException("Todo pagamento precisa ter valor maior que zero.");
                if (p.Parcelas < 1 || p.Parcelas > VendaPagamento.ParcelasMaximas)
                    throw new ValidacaoVendaException($"O número de parcelas deve ser entre 1 e {VendaPagamento.ParcelasMaximas}.");
                if (p.FormaPagamento != FormaPagamento.CartaoCredito && p.Parcelas != 1)
                    throw new ValidacaoVendaException("Somente o cartão de crédito pode ser parcelado.");
            }
        }

        private static string DescreverPagamentos(IEnumerable<VendaPagamento> pagamentos) =>
            string.Join(" + ", pagamentos.Select(p => $"{p.DescricaoCompleta} R$ {Fmt(p.Valor)}"));

        private static string Fmt(decimal v) => v.ToString("N2", new CultureInfo("pt-BR"));

        public Venda ObterVenda(int id) => _vendas.ObterPorId(id);

        public List<VendaEdicao> ListarEdicoes(int vendaId) => _vendas.ListarEdicoes(vendaId);

        public List<Venda> ListarPorPeriodo(DateTime inicio, DateTime fim) => _vendas.ListarPorPeriodo(inicio, fim);

        public List<Venda> ListarDoDia(DateTime data) => _vendas.ListarPorPeriodo(data.Date, data.Date.AddDays(1));
    }
}
