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
    public class HistoricoFechamentosForm : JanelaBase
    {
        private readonly CaixaService _service = new CaixaService();
        private DateTimePicker _dtInicio, _dtFim;
        private DataGridView _grid;
        private FechamentoCaixa[] _itens = new FechamentoCaixa[0];

        public HistoricoFechamentosForm()
        {
            Text = "Histórico de Fechamentos de Caixa";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(760, 520);
            BackColor = Theme.FundoConteudo;
            Font = Theme.FonteBase;

            Controls.Add(new Label { Text = "De:", Location = new Point(16, 20), AutoSize = true });
            _dtInicio = new DateTimePicker { Location = new Point(46, 16), Width = 120, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddMonths(-1) };
            Controls.Add(_dtInicio);

            Controls.Add(new Label { Text = "Até:", Location = new Point(180, 20), AutoSize = true });
            _dtFim = new DateTimePicker { Location = new Point(212, 16), Width = 120, Format = DateTimePickerFormat.Short, Value = DateTime.Today };
            Controls.Add(_dtFim);

            var btnBuscar = new BotaoAcao(primario: false) { Text = "Buscar", Location = new Point(350, 14) };
            btnBuscar.Click += (s, e) => Carregar();
            Controls.Add(btnBuscar);

            var btnPdf = new BotaoAcao { Text = "Gerar PDF do fechamento selecionado", Location = new Point(450, 14) };
            btnPdf.Click += (s, e) => GerarPdfSelecionado();
            Controls.Add(btnPdf);

            _grid = new DataGridView
            {
                Location = new Point(16, 56),
                Size = new Size(710, 400),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            GridEstilo.Aplicar(_grid);
            _grid.Columns.Add("Data", "Data");
            _grid.Columns.Add("Qtd", "Vendas");
            _grid.Columns.Add("Faturamento", "Faturamento");
            _grid.Columns.Add("Custo", "Custo");
            _grid.Columns.Add("Lucro", "Lucro bruto");
            Controls.Add(_grid);

            Carregar();
        }

        private void Carregar()
        {
            var lista = _service.Historico(_dtInicio.Value.Date, _dtFim.Value.Date);
            _itens = lista.ToArray();
            _grid.Rows.Clear();
            foreach (var f in _itens)
                _grid.Rows.Add(f.Data.ToString("dd/MM/yyyy"), f.QuantidadeVendas, $"R$ {f.FaturamentoTotal:0.00}", $"R$ {f.CustoTotal:0.00}", $"R$ {f.LucroBruto:0.00}");
        }

        private void GerarPdfSelecionado()
        {
            if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Index >= _itens.Length)
            {
                MessageBox.Show("Selecione um fechamento na lista.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var fechamento = _itens[_grid.SelectedRows[0].Index];
            try
            {
                var loja = new ConfiguracaoRepository().ObterLojaConfig();
                var pasta = Path.Combine(Path.GetTempPath(), "AG3_Fechamentos");
                var caminho = new FechamentoPdfService().GerarArquivo(fechamento, loja, pasta);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível gerar o PDF:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
