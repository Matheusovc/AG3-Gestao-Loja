using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data.Repositories;
using AG3.Data.Services;
using AG3.Reports;

namespace AG3.App.Forms
{
    public class HistoricoVendasView : UserControl, IAtualizavel
    {
        private readonly VendaService _service = new VendaService();
        private DateTimePicker _dtInicio, _dtFim;
        private DataGridView _grid;
        private Venda[] _vendasExibidas = new Venda[0];

        public HistoricoVendasView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            MontarLayout();
        }

        private void MontarLayout()
        {
            Controls.Add(new Label { Text = "Histórico de Vendas", Font = Theme.FonteTitulo, AutoSize = true, Location = new Point(0, 0) });

            Controls.Add(new Label { Text = "De:", Location = new Point(0, 56), AutoSize = true });
            _dtInicio = new DateTimePicker { Location = new Point(30, 52), Width = 130, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(-7) };
            Controls.Add(_dtInicio);

            Controls.Add(new Label { Text = "Até:", Location = new Point(175, 56), AutoSize = true });
            _dtFim = new DateTimePicker { Location = new Point(210, 52), Width = 130, Format = DateTimePickerFormat.Short, Value = DateTime.Today };
            Controls.Add(_dtFim);

            var btnBuscar = new BotaoAcao(primario: false) { Text = "Buscar", Location = new Point(355, 50) };
            btnBuscar.Click += (s, e) => Carregar();
            Controls.Add(btnBuscar);

            var btnReimprimir = new BotaoAcao { Text = "Reimprimir recibo da venda selecionada", Location = new Point(460, 50) };
            btnReimprimir.Click += (s, e) => ReimprimirSelecionada();
            Controls.Add(btnReimprimir);

            _grid = new DataGridView
            {
                Location = new Point(0, 100),
                Size = new Size(1000, 440),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            GridEstilo.Aplicar(_grid);
            _grid.Columns.Add("Numero", "Nº");
            _grid.Columns.Add("DataHora", "Data/Hora");
            _grid.Columns.Add("Cliente", "Cliente");
            _grid.Columns.Add("Itens", "Itens");
            _grid.Columns.Add("Pagamento", "Pagamento");
            _grid.Columns.Add("Total", "Total");
            Controls.Add(_grid);
        }

        private void Carregar()
        {
            var vendas = _service.ListarPorPeriodo(_dtInicio.Value.Date, _dtFim.Value.Date.AddDays(1));
            _vendasExibidas = vendas.ToArray();
            _grid.Rows.Clear();
            foreach (var v in _vendasExibidas)
            {
                var formas = string.Join(", ", v.Pagamentos.Select(p => p.FormaPagamento.Descricao()));
                _grid.Rows.Add(v.NumeroVenda, v.DataHora.ToString("dd/MM/yyyy HH:mm"), v.ClienteNome, v.Itens.Count, formas, $"R$ {v.ValorTotal:0.00}");
            }
        }

        private void ReimprimirSelecionada()
        {
            if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Index >= _vendasExibidas.Length)
            {
                MessageBox.Show("Selecione uma venda na lista.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var venda = _vendasExibidas[_grid.SelectedRows[0].Index];
            try
            {
                var loja = new ConfiguracaoRepository().ObterLojaConfig();
                var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Recibos AG3");
                var caminho = new ReciboPdfService().GerarArquivo(venda, loja, pasta, MainForm.CaminhoLogo);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível gerar o recibo:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public void AtualizarDados() => Carregar();
    }
}
