using System;
using System.Collections.Generic;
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
    public class VendaView : TelaBase, IAtualizavel
    {
        private readonly VendaService _vendaService = new VendaService();
        private readonly ProdutoRepository _produtoRepo = new ProdutoRepository();

        private TextBox _txtBusca;
        private ListBox _lstResultados;
        private NumericUpDown _numQuantidadeAdicionar;
        private DataGridView _gridItens;
        private TextBox _txtCliente;
        private PainelPagamento _pagamento;
        private Label _lblTotal;

        private readonly Timer _debounce = new Timer { Interval = 200 };
        private readonly List<VendaItem> _itens = new List<VendaItem>();
        // Preço de catálogo (cadastro) de cada item, só para comparar com o preço cobrado
        // na venda e colorir a célula (vermelho = desconto, verde = acréscimo).
        private readonly Dictionary<VendaItem, decimal> _precoCatalogo = new Dictionary<VendaItem, decimal>();

        public VendaView()
        {
            Dock = DockStyle.Fill;
            MontarLayout();
            _debounce.Tick += (s, e) => { _debounce.Stop(); Buscar(); };
        }

        private void MontarLayout()
        {
            // TableLayoutPanel: a coluna esquerda (produtos/itens) estica com a janela e a
            // direita (cliente/pagamento/finalizar) tem largura fixa e rola se faltar altura.
            var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.FundoConteudo };
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
            raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(raiz);

            raiz.Controls.Add(MontarColunaEsquerda(), 0, 0);
            raiz.Controls.Add(MontarColunaDireita(), 1, 0);
        }

        private Control MontarColunaEsquerda()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.FundoConteudo };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int r = 0;
            void LinhaAuto() => t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            LinhaAuto();
            var cabecalho = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 8) };
            cabecalho.Controls.Add(new Label { Text = "Nova Venda", Font = Theme.FonteTitulo, AutoSize = true, Margin = new Padding(0, 0, 16, 0) });
            cabecalho.Controls.Add(new Label { Text = "Atalhos:  F2 buscar produto  ·  F12 finalizar venda", ForeColor = Theme.TextoSecundario, AutoSize = true, Margin = new Padding(0, 10, 0, 0) });
            t.Controls.Add(cabecalho, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label { Text = "1) Busque o produto pelo código ou nome (Enter adiciona o primeiro):", AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, r++);

            LinhaAuto();
            _txtBusca = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
            _txtBusca.TextChanged += (s, e) => { _debounce.Stop(); _debounce.Start(); };
            _txtBusca.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { _debounce.Stop(); Buscar(); AdicionarPrimeiroResultado(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down && _lstResultados.Items.Count > 0) { _lstResultados.Focus(); e.SuppressKeyPress = true; }
            };
            t.Controls.Add(_txtBusca, 0, r++);

            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
            _lstResultados = new ListBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            _lstResultados.DoubleClick += (s, e) => AdicionarSelecionado();
            _lstResultados.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AdicionarSelecionado(); e.SuppressKeyPress = true; } };
            t.Controls.Add(_lstResultados, 0, r++);

            LinhaAuto();
            var linhaAdd = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
            linhaAdd.Controls.Add(new Label { Text = "2) Quantidade:", AutoSize = true, Margin = new Padding(0, 10, 6, 0) });
            _numQuantidadeAdicionar = new NumericUpDown { Width = 60, Minimum = 1, Maximum = 99999, Value = 1, Margin = new Padding(0, 6, 12, 0) };
            _numQuantidadeAdicionar.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AdicionarSelecionado(); e.SuppressKeyPress = true; } };
            linhaAdd.Controls.Add(_numQuantidadeAdicionar);
            var btnAdicionarProduto = new BotaoAcao { Text = "Adicionar produto à venda", AutoSize = false, Height = 36, Width = 230, Margin = new Padding(0) };
            btnAdicionarProduto.Click += (s, e) => AdicionarSelecionado();
            linhaAdd.Controls.Add(btnAdicionarProduto);
            t.Controls.Add(linhaAdd, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label { Text = "Itens da venda:", Font = Theme.FonteSubtitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, r++);

            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _gridItens = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
            GridEstilo.Aplicar(_gridItens);
            _gridItens.ReadOnly = false;
            _gridItens.Columns.Add("Codigo", "Código");
            _gridItens.Columns["Codigo"].ReadOnly = true;
            _gridItens.Columns.Add("Nome", "Produto");
            _gridItens.Columns["Nome"].ReadOnly = true;
            _gridItens.Columns.Add(new DataGridViewTextBoxColumn { Name = "Quantidade", HeaderText = "Qtd" });
            _gridItens.Columns.Add(new DataGridViewTextBoxColumn { Name = "PrecoUnitario", HeaderText = "Preço R$" });
            _gridItens.Columns.Add("Subtotal", "Subtotal");
            _gridItens.Columns["Subtotal"].ReadOnly = true;
            _gridItens.Columns.Add(new DataGridViewButtonColumn { Name = "Remover", HeaderText = "", Text = "Remover", UseColumnTextForButtonValue = true });
            _gridItens.Columns["Codigo"].FillWeight = 16;
            _gridItens.Columns["Nome"].FillWeight = 30;
            _gridItens.Columns["Quantidade"].FillWeight = 9;
            _gridItens.Columns["PrecoUnitario"].FillWeight = 14;
            _gridItens.Columns["Subtotal"].FillWeight = 15;
            _gridItens.Columns["Remover"].FillWeight = 16;
            _gridItens.CellEndEdit += GridItens_CellEndEdit;
            _gridItens.CellContentClick += GridItens_CellContentClick;
            t.Controls.Add(_gridItens, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label
            {
                Text = "Dica: clique na coluna \"Qtd\" ou \"Preço R$\" para editar. Preço em vermelho = desconto, verde = acréscimo.",
                ForeColor = Theme.TextoSecundario,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            }, 0, r++);

            LinhaAuto();
            _lblTotal = new Label { Text = "Total: R$ 0,00", Font = Theme.FonteGrande, AutoSize = true };
            t.Controls.Add(_lblTotal, 0, r++);

            return t;
        }

        private Control MontarColunaDireita()
        {
            // Painel rolável: em telas baixas o usuário rola, nunca perde o FINALIZAR.
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 0, 4, 0), BackColor = Theme.FundoConteudo };
            var t = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Theme.FundoConteudo };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scroll.Controls.Add(t);

            int r = 0;
            void Linha(Control c) { t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.Controls.Add(c, 0, r++); }

            Linha(new Label { Text = "Cliente (opcional):", AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
            _txtCliente = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
            Linha(_txtCliente);

            _pagamento = new PainelPagamento { Margin = new Padding(0) };
            Linha(_pagamento);

            var btnFinalizar = new BotaoAcao { Text = "FINALIZAR VENDA  (F12)", AutoSize = false, Height = 52, Dock = DockStyle.Fill, Font = Theme.FonteSubtitulo, Margin = new Padding(0, 0, 0, 8) };
            btnFinalizar.Click += (s, e) => FinalizarVenda();
            Linha(btnFinalizar);

            var btnLimpar = new BotaoAcao(primario: false) { Text = "Cancelar venda atual", AutoSize = false, Height = 36, Dock = DockStyle.Fill };
            btnLimpar.Click += (s, e) => ConfirmarELimpar();
            Linha(btnLimpar);

            return scroll;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F2) { _txtBusca.Focus(); _txtBusca.SelectAll(); return true; }
            if (keyData == Keys.F12) { FinalizarVenda(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void Buscar()
        {
            var termo = _txtBusca.Text.Trim();
            _lstResultados.Items.Clear();
            if (termo.Length == 0) return;

            foreach (var produto in _vendaService.BuscarProdutos(termo).Take(20))
                _lstResultados.Items.Add(new ItemResultado(produto));

            if (_lstResultados.Items.Count > 0)
                _lstResultados.SelectedIndex = 0;
        }

        private void AdicionarPrimeiroResultado()
        {
            if (_lstResultados.Items.Count > 0)
                AdicionarProduto(((ItemResultado)_lstResultados.Items[0]).Produto, (int)_numQuantidadeAdicionar.Value);
            else if (_txtBusca.Text.Trim().Length > 0)
                MessageBox.Show(FindForm(), "Nenhum produto encontrado com esse código ou nome.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void AdicionarSelecionado()
        {
            if (_lstResultados.SelectedItem is ItemResultado item)
                AdicionarProduto(item.Produto, (int)_numQuantidadeAdicionar.Value);
            else
                MessageBox.Show(FindForm(), "Busque e selecione um produto na lista antes de adicionar.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void AdicionarProduto(Produto produto, int quantidadeAdicionar)
        {
            var existente = _itens.FirstOrDefault(i => i.ProdutoId == produto.Id);
            int quantidadeAtualNoCarrinho = existente?.Quantidade ?? 0;
            int quantidadeFinal = quantidadeAtualNoCarrinho + quantidadeAdicionar;

            if (quantidadeFinal > produto.QuantidadeEstoque)
            {
                MessageBox.Show(FindForm(), $"Estoque insuficiente para \"{produto.Nome}\" (disponível: {produto.QuantidadeEstoque}, já na venda: {quantidadeAtualNoCarrinho}).",
                    "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (existente != null)
            {
                existente.Quantidade = quantidadeFinal;
            }
            else
            {
                var novoItem = new VendaItem
                {
                    ProdutoId = produto.Id,
                    CodigoProduto = produto.Codigo,
                    NomeProduto = produto.Nome,
                    Quantidade = quantidadeAdicionar,
                    PrecoUnitario = produto.PrecoVenda,
                    PrecoCustoUnitario = produto.PrecoCusto
                };
                _itens.Add(novoItem);
                _precoCatalogo[novoItem] = produto.PrecoVenda;
            }

            _txtBusca.Clear();
            _lstResultados.Items.Clear();
            _numQuantidadeAdicionar.Value = 1;
            _txtBusca.Focus();
            AtualizarGridItens();
        }

        private void GridItens_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _itens.Count) return;
            var nomeColuna = _gridItens.Columns[e.ColumnIndex].Name;
            var item = _itens[e.RowIndex];
            var texto = _gridItens.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();

            if (nomeColuna == "Quantidade")
            {
                if (!int.TryParse(texto, out var novaQuantidade) || novaQuantidade <= 0)
                {
                    AtualizarGridItens();
                    return;
                }
                var produto = _produtoRepo.ObterPorId(item.ProdutoId.Value);
                if (novaQuantidade > produto.QuantidadeEstoque)
                {
                    MessageBox.Show(FindForm(), $"Estoque disponível para \"{item.NomeProduto}\": {produto.QuantidadeEstoque}.",
                        "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    novaQuantidade = produto.QuantidadeEstoque;
                }
                item.Quantidade = novaQuantidade;
            }
            else if (nomeColuna == "PrecoUnitario")
            {
                if (!Formato.TentarLerValor(texto, out var novoPreco) || novoPreco <= 0)
                {
                    MessageBox.Show(FindForm(), "Preço inválido. Digite um valor maior que zero, por exemplo 134,90.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    AtualizarGridItens();
                    return;
                }
                item.PrecoUnitario = novoPreco;
            }
            else
            {
                return;
            }

            AtualizarGridItens();
        }

        private void GridItens_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == _gridItens.Columns["Remover"].Index && e.RowIndex < _itens.Count)
            {
                _precoCatalogo.Remove(_itens[e.RowIndex]);
                _itens.RemoveAt(e.RowIndex);
                AtualizarGridItens();
            }
        }

        private void AtualizarGridItens()
        {
            _gridItens.Rows.Clear();
            foreach (var item in _itens)
            {
                int linha = _gridItens.Rows.Add(item.CodigoProduto, item.NomeProduto, item.Quantidade, item.PrecoUnitario.ToString("N2"), $"R$ {item.Subtotal:N2}");
                if (_precoCatalogo.TryGetValue(item, out var precoCatalogo))
                {
                    var celaPreco = _gridItens.Rows[linha].Cells["PrecoUnitario"];
                    if (item.PrecoUnitario < precoCatalogo) celaPreco.Style.ForeColor = Theme.Vermelho;
                    else if (item.PrecoUnitario > precoCatalogo) celaPreco.Style.ForeColor = Theme.Verde;
                }
            }
            _gridItens.ClearSelection();

            var total = _itens.Sum(i => i.Subtotal);
            _lblTotal.Text = $"Total: R$ {total:N2}";
            _pagamento.TotalVenda = total;
        }

        private void FinalizarVenda()
        {
            if (_gridItens.IsCurrentCellInEditMode) _gridItens.EndEdit();

            if (_itens.Count == 0)
            {
                MessageBox.Show(FindForm(), "Adicione ao menos um produto à venda antes de finalizar.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!_pagamento.TentarObterPagamentosFinais(out var pagamentos, out var troco, out var erro))
            {
                MessageBox.Show(FindForm(), erro, "AG3 — Pagamento incompleto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var venda = new Venda
            {
                ClienteNome = string.IsNullOrWhiteSpace(_txtCliente.Text) ? null : _txtCliente.Text.Trim(),
                Itens = _itens.ToList(),
                Pagamentos = pagamentos
            };

            try
            {
                var vendaGravada = _vendaService.FinalizarVenda(venda);
                MessageBox.Show(FindForm(), $"Venda nº {vendaGravada.NumeroVenda} registrada com sucesso!\nEstoque atualizado." +
                    (troco > 0 ? $"\n\nTROCO: R$ {troco:N2}" : ""), "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Recibo.PerguntarEEmitir(FindForm(), vendaGravada);
                LimparVenda();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "AG3 — Não foi possível concluir a venda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ConfirmarELimpar()
        {
            if (_itens.Count > 0 &&
                MessageBox.Show(FindForm(), "Cancelar a venda atual? Os itens adicionados serão descartados.", "AG3",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            LimparVenda();
        }

        private void LimparVenda()
        {
            _itens.Clear();
            _precoCatalogo.Clear();
            _txtCliente.Clear();
            _pagamento.Limpar();
            AtualizarGridItens();
            _txtBusca.Focus();
        }

        // Não limpa a venda ao voltar para esta tela: se o funcionário sair no meio de uma
        // venda (para consultar o estoque, por exemplo), os itens continuam lá.
        public void AtualizarDados() => _txtBusca.Focus();

        private class ItemResultado
        {
            public Produto Produto { get; }
            public ItemResultado(Produto produto) => Produto = produto;
            public override string ToString() => $"{Produto.Codigo} — {Produto.Nome} ({Produto.Tamanho}) — R$ {Produto.PrecoVenda:N2} — estoque: {Produto.QuantidadeEstoque}";
        }
    }
}
