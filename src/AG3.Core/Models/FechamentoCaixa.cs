using System;

namespace AG3.Core.Models
{
    public class FechamentoCaixa
    {
        public int Id { get; set; }
        public DateTime Data { get; set; }
        public int QuantidadeVendas { get; set; }
        public decimal TotalDinheiro { get; set; }
        public decimal TotalPix { get; set; }
        public decimal TotalDebito { get; set; }
        public decimal TotalCredito { get; set; }
        public decimal FaturamentoTotal { get; set; }
        public decimal CustoTotal { get; set; }
        public decimal LucroBruto { get; set; }
        public DateTime FechadoEm { get; set; }
        public string Observacoes { get; set; }
    }
}
