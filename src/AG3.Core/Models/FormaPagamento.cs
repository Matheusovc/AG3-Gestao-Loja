namespace AG3.Core.Models
{
    public enum FormaPagamento
    {
        Dinheiro = 0,
        Pix = 1,
        CartaoDebito = 2,
        CartaoCredito = 3
    }

    public static class FormaPagamentoExtensions
    {
        public static string Descricao(this FormaPagamento forma)
        {
            switch (forma)
            {
                case FormaPagamento.Dinheiro: return "Dinheiro";
                case FormaPagamento.Pix: return "Pix";
                case FormaPagamento.CartaoDebito: return "Cartão de Débito";
                case FormaPagamento.CartaoCredito: return "Cartão de Crédito";
                default: return forma.ToString();
            }
        }
    }
}
