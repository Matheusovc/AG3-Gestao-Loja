using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data.Services;

namespace AG3.App.Forms
{
    public class HistoricoVendasView : TelaBase, IAtualizavel
    {
        private readonly VendaService _service = new VendaService();
        private readonly CaixaService _caixa = new CaixaService();
        private DateTimePicker _dtInicio, _dtFim;
        private DataGridView _grid;
        private Label _lblResumo;
        private Venda[] _vendasExibidas = new Venda[0];

        public HistoricoVendasView()
        {
            Dock = DockStyle.Fill;
            AutoScroll = true;
            MontarLayout();
        }

        private void MontarLayout()
        {
            Controls.Add(new Label { Text = "Histórico de Vendas", Font = Theme.FonteTitulo, AutoSize = true, Location = new Point(0, 0) });

            var filtros = new FlowLayoutPanel
            {
                Location = new Point(0, 46), Size = new Size(1000, 44), WrapContents = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            filtros.Controls.Add(new Label { Text = "De:", AutoSize = true, Margin = new Padding(0, 10, 4, 0) });
            _dtInicio = new DateTimePicker { Width = 120, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 6, 10, 0) };
            filtros.Controls.Add(_dtInicio);
            filtros.Controls.Add(new Label { Text = "Até:", AutoSize = true, Margin = new Padding(0, 10, 4, 0) });
            _dtFim = new DateTimePicker { Width = 120, Format = DateTimePickerFormat.Short, Value = DateTime.Today, Margin = new Padding(0, 6, 10, 0) };
            filtros.Controls.Add(_dtFim);
            var btnBuscar = new BotaoAcao(primario: false) { Text = "Buscar", Margin = new Padding(0, 2, 6, 0) };
            btnBuscar.Click += (s, e) => Carregar();
            filtros.Controls.Add(btnBuscar);
            var btnHoje = new BotaoAcao(primario: false) { Text = "Hoje", Margin = new Padding(0, 2, 16, 0) };
            btnHoje.Click += (s, e) => { _dtInicio.Value = DateTime.Today; _dtFim.Value = DateTime.Today; Carregar(); };
            filtros.Controls.Add(btnHoje);
            Controls.Add(filtros);

            var acoes = new FlowLayoutPanel
            {
                Location = new Point(0, 94), Size = new Size(1000, 44), WrapContents = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            var btnEditar = new BotaoAcao { Text = "Corrigir venda selecionada", Margin = new Padding(0, 0, 8, 0) };
            btnEditar.Click += (s, e) => EditarSelecionada();
            acoes.Controls.Add(btnEditar);
            var btnReimprimir = new BotaoAcao(primario: false) { Text = "Reimprimir recibo", Margin = new Padding(0, 0, 16, 0) };
            btnReimprimir.Click += (s, e) => ReimprimirSelecionada();
            acoes.Controls.Add(btnReimprimir);
            _lblResumo = new Label { AutoSize = true, ForeColor = Theme.TextoSecundario, Margin = new Padding(0, 10, 0, 0) };
            acoes.Controls.Add(_lblResumo);
            Controls.Add(acoes);

            _grid = new DataGridView
            {
                Location = new Point(0, 144),
                Size = new Size(1000, 420),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            GridEstilo.Aplicar(_grid);
            _grid.Columns.Add("Numero", "Nº");
            _grid.Columns.Add("DataHora", "Data/Hora");
            _grid.Columns.Add("Cliente", "Cliente");
            _grid.Columns.Add("Itens", "Produtos");
            _grid.Columns.Add("Pagamento", "Pagamento");
            _grid.Columns.Add("Total", "Total");
            _grid.Columns["Numero"].FillWeight = 6;
            _grid.Columns["DataHora"].FillWeight = 14;
            _grid.Columns["Cliente"].FillWeight = 14;
            _grid.Columns["Itens"].FillWeight = 30;
            _grid.Columns["Pagamento"].FillWeight = 24;
            _grid.Columns["Total"].FillWeight = 12;
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) EditarSelecionada(); };
            Controls.Add(_grid);
        }

        private void Carregar()
        {
            int? idSelecionado = Selecionada()?.Id;
            var vendas = _service.ListarPorPeriodo(_dtInicio.Value.Date, _dtFim.Value.Date.AddDays(1));
            _vendasExibidas = vendas.ToArray();
            _grid.Rows.Clear();
            foreach (var v in _vendasExibidas)
            {
                var produtos = string.Join(", ", v.Itens.Select(i => i.Quantidade > 1 ? $"{i.Quantidade}x {i.NomeProduto}" : i.NomeProduto));
                var formas = string.Join(" + ", v.Pagamentos.Select(p => p.DescricaoCompleta));
                int linha = _grid.Rows.Add(v.NumeroVenda, v.DataHora.ToString("dd/MM/yyyy HH:mm"), v.ClienteNome, produtos, formas, $"R$ {v.ValorTotal:N2}");
                if (v.Id == idSelecionado) _grid.Rows[linha].Selected = true;
            }
            if (idSelecionado == null) _grid.ClearSelection();
            _lblResumo.Text = $"{_vendasExibidas.Length} venda(s) · Total R$ {_vendasExibidas.Sum(v => v.ValorTotal):N2}";
        }

        private Venda Selecionada() =>
            _grid.SelectedRows.Count > 0 && _grid.SelectedRows[0].Index < _vendasExibidas.Length
                ? _vendasExibidas[_grid.SelectedRows[0].Index]
                : null;

        private void EditarSelecionada()
        {
            var resumida = Selecionada();
            if (resumida == null)
            {
                MessageBox.Show(FindForm(), "Selecione uma venda na lista.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // Checa antes de abrir: não adianta corrigir e só descobrir no final que o caixa está fechado.
            if (_caixa.CaixaJaFechado(resumida.DataHora.Date))
            {
                MessageBox.Show(FindForm(), new CaixaFechadoException(resumida.DataHora.Date).Message, "AG3 — Caixa fechado",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var venda = _service.ObterVenda(resumida.Id); // dados frescos do banco
            using (var f = new EditarVendaForm(venda))
            {
                if (f.ShowDialog(FindForm()) == DialogResult.OK)
                    Carregar();
            }
        }

        private void ReimprimirSelecionada()
        {
            var venda = Selecionada();
            if (venda == null)
            {
                MessageBox.Show(FindForm(), "Selecione uma venda na lista.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Recibo.Gerar(FindForm(), _service.ObterVenda(venda.Id), abrir: true);
        }

        public void AtualizarDados() => Carregar();
    }
}
