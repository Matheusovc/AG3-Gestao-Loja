using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data.Services;

namespace AG3.App.Forms
{
    public class EstoqueView : TelaBase, IAtualizavel
    {
        private readonly EstoqueService _service = new EstoqueService();

        private TextBox _txtBusca;
        private ComboBox _cmbMarca;
        private CheckBox _chkEstoqueBaixo;
        private CheckBox _chkSomenteAtivos;
        private DataGridView _grid;
        private Produto[] _produtosExibidos = new Produto[0];
        private readonly Timer _debounce = new Timer { Interval = 250 };

        public EstoqueView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            MontarLayout();
            _debounce.Tick += (s, e) => { _debounce.Stop(); CarregarGrid(); };
        }

        private void MontarLayout()
        {
            var titulo = new Label { Text = "Estoque", Font = Theme.FonteTitulo, AutoSize = true, Location = new Point(0, 0) };
            Controls.Add(titulo);

            var painelFiltros = new FlowLayoutPanel
            {
                Location = new Point(0, 48),
                Size = new Size(1000, 56), // campos de filtro inteiros (antes cortava a parte de baixo)
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(painelFiltros);

            _txtBusca = new TextBox { Width = 240 };
            _txtBusca.TextChanged += (s, e) => { _debounce.Stop(); _debounce.Start(); };
            painelFiltros.Controls.Add(Rotular("Buscar por código ou nome:", _txtBusca));

            _cmbMarca = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbMarca.SelectedIndexChanged += (s, e) => CarregarGrid();
            painelFiltros.Controls.Add(Rotular("Marca:", _cmbMarca));

            _chkEstoqueBaixo = new CheckBox { Text = "Somente estoque baixo", AutoSize = true, Padding = new Padding(0, 8, 0, 0) };
            _chkEstoqueBaixo.CheckedChanged += (s, e) => CarregarGrid();
            painelFiltros.Controls.Add(_chkEstoqueBaixo);

            _chkSomenteAtivos = new CheckBox { Text = "Somente ativos", AutoSize = true, Checked = true, Padding = new Padding(16, 8, 0, 0) };
            _chkSomenteAtivos.CheckedChanged += (s, e) => CarregarGrid();
            painelFiltros.Controls.Add(_chkSomenteAtivos);

            var painelBotoes = new FlowLayoutPanel
            {
                Location = new Point(0, 106),
                Size = new Size(1000, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(painelBotoes);

            var btnNovo = new BotaoAcao { Text = "+ Novo Produto" };
            btnNovo.Click += (s, e) => AbrirCadastro(null);
            painelBotoes.Controls.Add(btnNovo);

            var btnEditar = new BotaoAcao(primario: false) { Text = "Editar selecionado" };
            btnEditar.Click += (s, e) => EditarSelecionado();
            painelBotoes.Controls.Add(btnEditar);

            var btnHierarquia = new BotaoAcao(primario: false) { Text = "Marcas / Categorias / Modelos" };
            btnHierarquia.Click += (s, e) => { new HierarquiaForm().ShowDialog(); CarregarFiltros(); CarregarGrid(); };
            painelBotoes.Controls.Add(btnHierarquia);

            _grid = new DataGridView
            {
                Location = new Point(0, 156),
                Size = new Size(1000, 388),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            GridEstilo.Aplicar(_grid);
            _grid.Columns.Add("Codigo", "Código");
            _grid.Columns.Add("Nome", "Produto");
            _grid.Columns.Add("Tamanho", "Tamanho");
            _grid.Columns.Add("Cor", "Cor");
            _grid.Columns.Add("PrecoVenda", "Preço venda");
            _grid.Columns.Add("Estoque", "Estoque");
            _grid.Columns.Add("Minimo", "Mínimo");
            _grid.CellDoubleClick += (s, e) => EditarSelecionado();
            Controls.Add(_grid);
        }

        private static Panel Rotular(string rotulo, Control controle)
        {
            var painel = new Panel { Width = controle.Width, Height = 52, Margin = new Padding(0, 0, 16, 0) };
            painel.Controls.Add(new Label { Text = rotulo, AutoSize = true, Location = new Point(0, 0), ForeColor = Theme.TextoSecundario });
            controle.Location = new Point(0, 18);
            painel.Controls.Add(controle);
            return painel;
        }

        private void CarregarFiltros()
        {
            var marcaSelecionada = _cmbMarca.SelectedValue as int?;
            _cmbMarca.DataSource = null;
            var marcas = _service.ListarMarcas();
            marcas.Insert(0, new Marca { Id = 0, Nome = "Todas as marcas" });
            _cmbMarca.DisplayMember = nameof(Marca.Nome);
            _cmbMarca.ValueMember = nameof(Marca.Id);
            _cmbMarca.DataSource = marcas;
        }

        private void CarregarGrid()
        {
            int? marcaId = _cmbMarca.SelectedValue is int id && id > 0 ? id : (int?)null;
            var produtos = _service.Listar(
                termoBusca: string.IsNullOrWhiteSpace(_txtBusca.Text) ? null : _txtBusca.Text.Trim(),
                marcaId: marcaId,
                somenteAtivos: _chkSomenteAtivos.Checked,
                somenteEstoqueBaixo: _chkEstoqueBaixo.Checked);

            _produtosExibidos = produtos.ToArray();
            _grid.Rows.Clear();
            foreach (var p in _produtosExibidos)
            {
                int linha = _grid.Rows.Add(p.Codigo, p.Nome, p.Tamanho, p.Cor, $"R$ {p.PrecoVenda:0.00}", p.QuantidadeEstoque, p.EstoqueMinimo);
                if (p.EstoqueBaixo)
                    _grid.Rows[linha].DefaultCellStyle.ForeColor = Theme.Vermelho;
                if (!p.Ativo)
                    _grid.Rows[linha].DefaultCellStyle.ForeColor = Theme.TextoSecundario;
            }
        }

        private void AbrirCadastro(Produto produto)
        {
            using (var form = new ProdutoCadastroForm(produto))
            {
                if (form.ShowDialog() == DialogResult.OK)
                    CarregarGrid();
            }
        }

        private void EditarSelecionado()
        {
            if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Index >= _produtosExibidos.Length)
            {
                MessageBox.Show("Selecione um produto na lista.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var produto = _produtosExibidos[_grid.SelectedRows[0].Index];
            AbrirCadastro(produto);
        }

        public void AtualizarDados()
        {
            CarregarFiltros();
            CarregarGrid();
        }
    }
}
