using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data.Repositories;
using AG3.Data.Services;
using AG3.Reports;

namespace AG3.App.Forms
{
    public class FechamentoCaixaView : TelaBase, IAtualizavel
    {
        private readonly CaixaService _service = new CaixaService();

        private DateTimePicker _dtData;
        private Label _lblStatus;
        private Label _lblQtd, _lblDinheiro, _lblPix, _lblDebito, _lblCredito, _lblFaturamento, _lblCusto, _lblLucro;
        private BotaoAcao _btnFechar;
        private BotaoAcao _btnReabrir;
        private FechamentoCaixa _atual;

        public FechamentoCaixaView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            MontarLayout();
        }

        private void MontarLayout()
        {
            Controls.Add(new Label { Text = "Fechamento de Caixa", Font = Theme.FonteTitulo, AutoSize = true, Location = new Point(0, 0) });

            Controls.Add(new Label { Text = "Data:", Location = new Point(0, 56), AutoSize = true });
            _dtData = new DateTimePicker { Location = new Point(45, 52), Width = 130, Format = DateTimePickerFormat.Short, Value = DateTime.Today };
            _dtData.ValueChanged += (s, e) => Carregar();
            Controls.Add(_dtData);

            _lblStatus = new Label { Location = new Point(190, 56), AutoSize = true, Font = Theme.FonteNegrito };
            Controls.Add(_lblStatus);

            var card = new CardPanel { Location = new Point(0, 100), Size = new Size(460, 330) };
            Controls.Add(card);

            int y = 16;
            _lblQtd = LinhaResumo(card, "Quantidade de vendas", ref y);
            _lblDinheiro = LinhaResumo(card, "Total em Dinheiro", ref y);
            _lblPix = LinhaResumo(card, "Total em Pix", ref y);
            _lblDebito = LinhaResumo(card, "Total em Cartão de Débito", ref y);
            _lblCredito = LinhaResumo(card, "Total em Cartão de Crédito", ref y);
            y += 8;
            _lblFaturamento = LinhaResumo(card, "FATURAMENTO TOTAL", ref y, destaque: true);
            _lblCusto = LinhaResumo(card, "(-) Custo dos produtos vendidos", ref y);
            _lblLucro = LinhaResumo(card, "LUCRO BRUTO ESTIMADO", ref y, destaque: true);

            _btnFechar = new BotaoAcao { Text = "Fechar caixa deste dia", Location = new Point(0, 448) };
            _btnFechar.Click += (s, e) => FecharCaixa();
            Controls.Add(_btnFechar);

            _btnReabrir = new BotaoAcao(primario: false) { Text = "Reabrir caixa deste dia", Location = new Point(0, 448), ForeColor = Theme.Vermelho };
            _btnReabrir.Click += (s, e) => ReabrirCaixa();
            Controls.Add(_btnReabrir);

            var btnPdf = new BotaoAcao(primario: false) { Text = "Gerar relatório em PDF", Location = new Point(240, 448) };
            btnPdf.Click += (s, e) => GerarPdf();
            Controls.Add(btnPdf);

            var btnHistorico = new BotaoAcao(primario: false) { Text = "Ver histórico de fechamentos", Location = new Point(480, 448) };
            btnHistorico.Click += (s, e) => new HistoricoFechamentosForm().ShowDialog();
            Controls.Add(btnHistorico);
        }

        private Label LinhaResumo(Control pai, string rotulo, ref int y, bool destaque = false)
        {
            var lblRotulo = new Label
            {
                Text = rotulo,
                Location = new Point(16, y),
                AutoSize = true,
                Font = destaque ? Theme.FonteNegrito : Theme.FonteBase
            };
            pai.Controls.Add(lblRotulo);
            var lblValor = new Label
            {
                Text = "R$ 0,00",
                Location = new Point(260, y),
                AutoSize = true,
                Font = destaque ? Theme.FonteSubtitulo : Theme.FonteNegrito
            };
            pai.Controls.Add(lblValor);
            y += destaque ? 32 : 26;
            return lblValor;
        }

        private void Carregar()
        {
            var data = _dtData.Value.Date;
            var fechado = _service.ObterFechamento(data);
            _atual = fechado ?? _service.ResumoDoDia(data);

            _lblStatus.Text = fechado != null ? $"CAIXA FECHADO em {fechado.FechadoEm:dd/MM/yyyy HH:mm}" : "Ainda não fechado (prévia ao vivo)";
            _lblStatus.ForeColor = fechado != null ? Theme.Verde : Theme.TextoSecundario;
            _btnFechar.Visible = fechado == null;
            _btnReabrir.Visible = fechado != null;

            _lblQtd.Text = _atual.QuantidadeVendas.ToString();
            _lblDinheiro.Text = $"R$ {_atual.TotalDinheiro:0.00}";
            _lblPix.Text = $"R$ {_atual.TotalPix:0.00}";
            _lblDebito.Text = $"R$ {_atual.TotalDebito:0.00}";
            _lblCredito.Text = $"R$ {_atual.TotalCredito:0.00}";
            _lblFaturamento.Text = $"R$ {_atual.FaturamentoTotal:0.00}";
            _lblCusto.Text = $"R$ {_atual.CustoTotal:0.00}";
            _lblLucro.Text = $"R$ {_atual.LucroBruto:0.00}";
        }

        private void FecharCaixa()
        {
            var data = _dtData.Value.Date;
            if (_atual.QuantidadeVendas == 0)
            {
                var confirmar = MessageBox.Show("Não há vendas registradas nesta data. Fechar o caixa mesmo assim?",
                    "AG3", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirmar != DialogResult.Yes) return;
            }

            try
            {
                _service.FecharCaixa(data);
                MessageBox.Show("Caixa fechado com sucesso.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Carregar();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ReabrirCaixa()
        {
            var data = _dtData.Value.Date;
            var confirmar = MessageBox.Show(
                $"Reabrir o caixa do dia {data:dd/MM/yyyy}? O fechamento salvo será apagado " +
                "(as vendas já registradas continuam intactas) e você poderá fechar de novo depois.",
                "AG3 — Reabrir caixa", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirmar != DialogResult.Yes) return;

            _service.ReabrirCaixa(data);
            Carregar();
        }

        private void GerarPdf()
        {
            try
            {
                var loja = new ConfiguracaoRepository().ObterLojaConfig();
                var pasta = Path.Combine(Path.GetTempPath(), "AG3_Fechamentos");
                var paraImprimir = _atual;
                if (paraImprimir.FechadoEm == default)
                    paraImprimir.FechadoEm = DateTime.Now;
                var caminho = new FechamentoPdfService().GerarArquivo(paraImprimir, loja, pasta);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível gerar o PDF:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public void AtualizarDados()
        {
            _dtData.Value = DateTime.Today;
            Carregar();
        }
    }
}
