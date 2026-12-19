using System;

namespace AG3.Core.Models
{
    public class Produto
    {
        public int Id { get; set; }
        public int ModeloId { get; set; }
        public string Codigo { get; set; }
        public string Tamanho { get; set; }
        public string Cor { get; set; }
        public string Nome { get; set; }
        public decimal PrecoCusto { get; set; }
        public decimal PrecoVenda { get; set; }
        public int QuantidadeEstoque { get; set; }
        public int EstoqueMinimo { get; set; } = 2;
        public bool Ativo { get; set; } = true;
        public DateTime CriadoEm { get; set; }
        public DateTime AtualizadoEm { get; set; }

        // Dados denormalizados para exibição em listas (preenchidos pelo repositório)
        public string MarcaNome { get; set; }
        public string CategoriaNome { get; set; }
        public string ModeloNome { get; set; }

        public bool EstoqueBaixo => QuantidadeEstoque <= EstoqueMinimo;
    }
}
