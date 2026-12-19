using System;
using System.Drawing;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Data.Services;

namespace AG3.App.Forms
{
    public class DashboardView : UserControl, IAtualizavel
    {
        private readonly VendaService _vendaService = new VendaService();
        private readonly CaixaService _caixaService = new CaixaService();
        private readonly EstoqueService _estoqueService = new EstoqueService();

        private Label _lblVendasHoje;
        private Label _lblFaturamentoHoje;
        private Label _lblLucroHoje;
        private Label _lblEstoqueBaixo;
        private DataGridView _gridEstoqueBaixo;

        public DashboardView()
        {
            BackColor = Theme.FundoConteudo;
            AutoScroll = true;
            MontarLayout();
        }

        private void MontarLayout()
        {
            var titulo = new Label
            {
                Text = "Dashboard",
                Font = Theme.FonteTitulo,
                ForeColor = Theme.Preto,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            Controls.Add(titulo);

            var painelCards = new FlowLayoutPanel
            {
                Location = new Point(0, 50),
                Size = new Size(1000, 150),
                FlowDirection = FlowDirection.LeftToRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(painelCards);

            painelCards.Controls.Add(CriarCard("Vendas hoje", out _lblVendasHoje, Theme.Preto));
            painelCards.Controls.Add(CriarCard("Faturamento hoje", out _lblFaturamentoHoje, Theme.Preto));
            painelCards.Controls.Add(CriarCard("Lucro bruto hoje", out _lblLucroHoje, Theme.Preto));
            painelCards.Controls.Add(CriarCard("Produtos com estoque baixo", out _lblEstoqueBaixo, Theme.Vermelho));

            var lblSecao = new Label
            {
                Text = "Produtos com estoque baixo",
                Font = Theme.FonteSubtitulo,
                AutoSize = true,
                Location = new Point(0, 215)
            };
            Controls.Add(lblSecao);

            _gridEstoqueBaixo = new DataGridView
            {
                Location = new Point(0, 245),
                Size = new Size(1000, 300),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            GridEstilo.Aplicar(_gridEstoqueBaixo);
            _gridEstoqueBaixo.Columns.Add("Codigo", "Código");
            _gridEstoqueBaixo.Columns.Add("Nome", "Produto");
            _gridEstoqueBaixo.Columns.Add("Estoque", "Em estoque");
            _gridEstoqueBaixo.Columns.Add("Minimo", "Mínimo");
            Controls.Add(_gridEstoqueBaixo);
        }

        private CardPanel CriarCard(string titulo, out Label valor, Color corValor)
        {
            var card = new CardPanel { Size = new Size(230, 120), Margin = new Padding(0, 0, 16, 0) };
            var lblTitulo = new Label
            {
                Text = titulo,
                ForeColor = Theme.TextoSecundario,
                Font = Theme.FonteBase,
                AutoSize = true,
                Location = new Point(16, 14)
            };
            var lblValor = new Label
            {
                Text = "—",
                ForeColor = corValor,
                Font = Theme.FonteGrande,
                AutoSize = true,
                Location = new Point(16, 40)
            };
            card.Controls.Add(lblTitulo);
            card.Controls.Add(lblValor);
            valor = lblValor;
            return card;
        }

        public void AtualizarDados()
        {
            var hoje = DateTime.Today;
            var resumo = _caixaService.ResumoDoDia(hoje);

            _lblVendasHoje.Text = resumo.QuantidadeVendas.ToString();
            _lblFaturamentoHoje.Text = $"R$ {resumo.FaturamentoTotal:0.00}";
            _lblLucroHoje.Text = $"R$ {resumo.LucroBruto:0.00}";

            var estoqueBaixo = _estoqueService.ProdutosEstoqueBaixo();
            _lblEstoqueBaixo.Text = estoqueBaixo.Count.ToString();

            _gridEstoqueBaixo.Rows.Clear();
            foreach (var produto in estoqueBaixo)
                _gridEstoqueBaixo.Rows.Add(produto.Codigo, produto.Nome, produto.QuantidadeEstoque, produto.EstoqueMinimo);
        }
    }
}
