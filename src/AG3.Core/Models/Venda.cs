using System;
using System.Collections.Generic;

namespace AG3.Core.Models
{
    public class Venda
    {
        public int Id { get; set; }
        public int NumeroVenda { get; set; }
        public DateTime DataHora { get; set; }
        public string ClienteNome { get; set; }
        public decimal ValorTotal { get; set; }
        public decimal CustoTotal { get; set; }
        public bool Cancelada { get; set; }

        public List<VendaItem> Itens { get; set; } = new List<VendaItem>();
        public List<VendaPagamento> Pagamentos { get; set; } = new List<VendaPagamento>();

        public decimal LucroBruto => ValorTotal - CustoTotal;
    }

    public class VendaItem
    {
        public int Id { get; set; }
        public int VendaId { get; set; }
        // Nulo para itens vendidos "sem cadastro" (fora do estoque): nesse caso não há
        // Produto ligado e o estoque não é movimentado.
        public int? ProdutoId { get; set; }
        public string CodigoProduto { get; set; }
        public string NomeProduto { get; set; }
        public int Quantidade { get; set; }
        public decimal PrecoUnitario { get; set; }
        public decimal PrecoCustoUnitario { get; set; }

        public bool SemCadastro => ProdutoId == null;
        public decimal Subtotal => PrecoUnitario * Quantidade;
        public decimal SubtotalCusto => PrecoCustoUnitario * Quantidade;
    }

    public class VendaPagamento
    {
        public const int ParcelasMaximas = 12;

        public int Id { get; set; }
        public int VendaId { get; set; }
        public FormaPagamento FormaPagamento { get; set; }
        public decimal Valor { get; set; }
        // Só faz sentido no crédito (1 = à vista). Nas demais formas é sempre 1.
        public int Parcelas { get; set; } = 1;

        public bool CreditoParcelado => FormaPagamento == FormaPagamento.CartaoCredito && Parcelas > 1;

        /// <summary>Ex.: "Pix", "Cartão de Crédito à vista", "Cartão de Crédito 3x".</summary>
        public string DescricaoCompleta =>
            FormaPagamento == FormaPagamento.CartaoCredito
                ? FormaPagamento.Descricao() + (Parcelas > 1 ? $" {Parcelas}x" : " à vista")
                : FormaPagamento.Descricao();
    }

    /// <summary>Registro de auditoria de uma correção feita numa venda já registrada.</summary>
    public class VendaEdicao
    {
        public int Id { get; set; }
        public int VendaId { get; set; }
        public DateTime DataHora { get; set; }
        public string Descricao { get; set; }
    }

    /// <summary>Nova versão de um item numa correção de venda (só nome e preço são editáveis).</summary>
    public class AlteracaoItemVenda
    {
        public int VendaItemId { get; set; }
        public string NovoNome { get; set; }
        public decimal NovoPrecoUnitario { get; set; }
    }
}
