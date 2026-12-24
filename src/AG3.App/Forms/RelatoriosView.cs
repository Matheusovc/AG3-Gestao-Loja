using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Data.Repositories;
using AG3.Data.Services;
using AG3.Reports;

namespace AG3.App.Forms
{
    /// <summary>Relatório por período: totais financeiros + produtos mais vendidos.</summary>
    public class RelatoriosView : TelaBase, IAtualizavel
    {
        private readonly CaixaService _caixaService = new CaixaService();
        private DateTimePicker _dtInicio, _dtFim;
        private Label _lblQtd, _lblFaturamento, _lblCusto, _lblLucro;
        private DataGridView _gridTop, _gridPagamentos;

        public RelatoriosView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            MontarLayout();
        }

        private void MontarLayout()
        {
            Controls.Add(new Label { Text = "Relatórios", Font = Theme.FonteTitulo, AutoSize = true, Location = new Point(0, 0) });

            Controls.Add(new Label { Text = "Período de:", Location = new Point(0, 56), AutoSize = true });
            _dtInicio = new DateTimePicker { Location = new Point(75, 52), Width = 130, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(-30) };
            Controls.Add(_dtInicio);

            Controls.Add(new Label { Text = "até:", Location = new Point(215, 56), AutoSize = true });
            _dtFim = new DateTimePicker { Location = new Point(250, 52), Width = 130, Format = DateTimePickerFormat.Short, Value = DateTime.Today };
            Controls.Add(_dtFim);

            var btnGerar = new BotaoAcao(primario: false) { Text = "Gerar relatório" };
            btnGerar.Location = new Point(395, 50);
            btnGerar.Click += (s, e) => Carregar();
            Controls.Add(btnGerar);

            var btnPdf = new BotaoAcao { Text = "Exportar resumo em PDF", Location = new Point(530, 50) };
            btnPdf.Click += (s, e) => ExportarPdf();
            Controls.Add(btnPdf);

            var card = new CardPanel { Location = new Point(0, 100), Size = new Size(420, 170) };
            Controls.Add(card);
            int y = 16;
            _lblQtd = LinhaResumo(card, "Quantidade de vendas", ref y);
            _lblFaturamento = LinhaResumo(card, "Faturamento do período", ref y);
            _lblCusto = LinhaResumo(card, "Custo dos produtos vendidos", ref y);
            _lblLucro = LinhaResumo(card, "Lucro bruto estimado", ref y);

            // Formas de pagamento no período (crédito separado em à vista / parcelado).
            _gridPagamentos = new DataGridView
            {
                Location = new Point(440, 100),
                Size = new Size(560, 170),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            GridEstilo.Aplicar(_gridPagamentos);
            _gridPagamentos.Columns.Add("Forma", "Forma de pagamento");
            _gridPagamentos.Columns.Add("Qtd", "Qtd.");
            _gridPagamentos.Columns.Add("Total", "Total");
            _gridPagamentos.Columns["Forma"].FillWeight = 55;
            _gridPagamentos.Columns["Qtd"].FillWeight = 15;
            _gridPagamentos.Columns["Total"].FillWeight = 30;
            Controls.Add(_gridPagamentos);

            Controls.Add(new Label { Text = "Produtos mais vendidos no período:", Font = Theme.FonteSubtitulo, Location = new Point(0, 290), AutoSize = true });
            _gridTop = new DataGridView
            {
                Location = new Point(0, 318),
                Size = new Size(1000, 250),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            GridEstilo.Aplicar(_gridTop);
            _gridTop.Columns.Add("Codigo", "Código");
            _gridTop.Columns.Add("Nome", "Produto");
            _gridTop.Columns.Add("Quantidade", "Qtd. vendida");
            _gridTop.Columns.Add("Total", "Total vendido");
            Controls.Add(_gridTop);
        }

        private Label LinhaResumo(Control pai, string rotulo, ref int y)
        {
            pai.Controls.Add(new Label { Text = rotulo, Location = new Point(16, y), AutoSize = true });
            var valor = new Label { Text = "—", Location = new Point(260, y), AutoSize = true, Font = Theme.FonteNegrito };
            pai.Controls.Add(valor);
            y += 32;
            return valor;
        }

        private void Carregar()
        {
            var resumo = _caixaService.ResumoPeriodo(_dtInicio.Value.Date, _dtFim.Value.Date);
            _lblQtd.Text = resumo.QuantidadeVendas.ToString();
            _lblFaturamento.Text = $"R$ {resumo.FaturamentoTotal:N2}";
            _lblCusto.Text = $"R$ {resumo.CustoTotal:N2}";
            _lblLucro.Text = $"R$ {resumo.LucroBruto:N2}";

            _gridPagamentos.Rows.Clear();
            foreach (var p in _caixaService.ResumoPagamentos(_dtInicio.Value.Date, _dtFim.Value.Date))
                _gridPagamentos.Rows.Add(p.Descricao, p.Quantidade, $"R$ {p.Total:N2}");
            _gridPagamentos.ClearSelection();

            _gridTop.Rows.Clear();
            foreach (var p in _caixaService.TopProdutos(_dtInicio.Value.Date, _dtFim.Value.Date))
                _gridTop.Rows.Add(string.IsNullOrWhiteSpace(p.Codigo) ? "s/ cód." : p.Codigo, p.Nome, p.Quantidade, $"R$ {p.Total:N2}");
            _gridTop.ClearSelection();
        }

        private void ExportarPdf()
        {
            try
            {
                var resumo = _caixaService.ResumoPeriodo(_dtInicio.Value.Date, _dtFim.Value.Date);
                resumo.FechadoEm = DateTime.Now;
                resumo.Observacoes = $"Resumo do período de {_dtInicio.Value:dd/MM/yyyy} até {_dtFim.Value:dd/MM/yyyy}.";
                var loja = new ConfiguracaoRepository().ObterLojaConfig();
                var pasta = Path.Combine(Path.GetTempPath(), "AG3_Relatorios");
                var caminho = new FechamentoPdfService().GerarArquivo(resumo, loja, pasta);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível gerar o PDF:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public void AtualizarDados() => Carregar();
    }
}
