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
    public class VendaView : UserControl, IAtualizavel
    {
        private readonly VendaService _vendaService = new VendaService();
        private readonly ProdutoRepository _produtoRepo = new ProdutoRepository();

        private TextBox _txtBusca;
        private ListBox _lstResultados;
        private NumericUpDown _numQuantidadeAdicionar;
        private DataGridView _gridItens;
        private DataGridView _gridPagamentos;
        private TextBox _txtCliente;
        private ComboBox _cmbForma;
        private NumericUpDown _numValorPagamento;
        private Label _lblTotal, _lblTotalPago, _lblFalta;

        private readonly Timer _debounce = new Timer { Interval = 200 };
        private readonly List<VendaItem> _itens = new List<VendaItem>();
        // Preço de catálogo (cadastro) de cada item, só para comparar com o preço cobrado
        // na venda e colorir a célula (vermelho = desconto, verde = acréscimo).
        private readonly Dictionary<VendaItem, decimal> _precoCatalogo = new Dictionary<VendaItem, decimal>();
        private readonly List<VendaPagamento> _pagamentos = new List<VendaPagamento>();

        public VendaView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            MontarLayout();
            _debounce.Tick += (s, e) => { _debounce.Stop(); Buscar(); };
        }

        private void MontarLayout()
        {
            // Layout inteiro em TableLayoutPanel: a coluna esquerda (produtos/itens) estica
            // com a janela e a direita (cliente/pagamento/finalizar) tem largura fixa. Como
            // nada usa posição em pixels, nenhuma função fica cortada em telas menores.
            var raiz = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(20),
                BackColor = Theme.FundoConteudo
            };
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
            t.Controls.Add(new Label { Text = "Nova Venda", Font = Theme.FonteTitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 12) }, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label { Text = "1) Busque o produto pelo código ou nome:", AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, r++);

            LinhaAuto();
            _txtBusca = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
            _txtBusca.TextChanged += (s, e) => { _debounce.Stop(); _debounce.Start(); };
            _txtBusca.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AdicionarPrimeiroResultado(); e.SuppressKeyPress = true; } };
            t.Controls.Add(_txtBusca, 0, r++);

            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
            _lstResultados = new ListBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            _lstResultados.DoubleClick += (s, e) => AdicionarSelecionado();
            t.Controls.Add(_lstResultados, 0, r++);

            LinhaAuto();
            var linhaAdd = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
            linhaAdd.Controls.Add(new Label { Text = "2) Quantidade:", AutoSize = true, Margin = new Padding(0, 10, 6, 0) });
            _numQuantidadeAdicionar = new NumericUpDown { Width = 60, Minimum = 1, Maximum = 99999, Value = 1, Margin = new Padding(0, 6, 12, 0) };
            linhaAdd.Controls.Add(_numQuantidadeAdicionar);
            var btnAdicionarProduto = new BotaoAcao { Text = "Adicionar produto à venda", AutoSize = false, Height = 36, Width = 230, Margin = new Padding(0, 0, 0, 0) };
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
            var colQtd = new DataGridViewTextBoxColumn { Name = "Quantidade", HeaderText = "Qtd" };
            _gridItens.Columns.Add(colQtd);
            var colPreco = new DataGridViewTextBoxColumn { Name = "PrecoUnitario", HeaderText = "Preço R$" };
            _gridItens.Columns.Add(colPreco);
            _gridItens.Columns.Add("Subtotal", "Subtotal");
            _gridItens.Columns["Subtotal"].ReadOnly = true;
            var colRemover = new DataGridViewButtonColumn { Name = "Remover", HeaderText = "", Text = "Remover", UseColumnTextForButtonValue = true };
            _gridItens.Columns.Add(colRemover);
            // Pesos de largura: o nome do produto ganha mais espaço; todas as colunas
            // sempre aparecem (modo Fill divide o espaço proporcionalmente, nunca corta).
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
            // Painel rolável + tabela que cresce conforme o conteúdo: em telas baixas o
            // usuário rola, nunca perde o botão FINALIZAR.
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 0, 0, 0), BackColor = Theme.FundoConteudo };

            var t = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Theme.FundoConteudo };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scroll.Controls.Add(t);

            int r = 0;
            void Linha(Control c) { t.RowStyles.Add(new RowStyle(SizeType.AutoSize)); t.Controls.Add(c, 0, r++); }

            Linha(new Label { Text = "Cliente (opcional):", AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
            _txtCliente = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
            Linha(_txtCliente);

            Linha(new Label { Text = "Forma de pagamento", Font = Theme.FonteSubtitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 6) });

            Linha(new Label { Text = "Forma:", AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            _cmbForma = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 8) };
            _cmbForma.Items.AddRange(Enum.GetValues(typeof(FormaPagamento)).Cast<FormaPagamento>().Select(f => (object)f.Descricao()).ToArray());
            _cmbForma.SelectedIndex = 0;
            Linha(_cmbForma);

            Linha(new Label { Text = "Valor (R$):", AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            _numValorPagamento = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 999999, DecimalPlaces = 2, Margin = new Padding(0, 0, 0, 8) };
            Linha(_numValorPagamento);

            var btnAddPagamento = new BotaoAcao { Text = "Adicionar esta forma de pagamento", AutoSize = false, Height = 38, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            btnAddPagamento.Click += (s, e) => AdicionarPagamento();
            Linha(btnAddPagamento);

            Linha(new Label { Text = "Pagamentos adicionados:", AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            _gridPagamentos = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
            GridEstilo.Aplicar(_gridPagamentos);
            _gridPagamentos.Columns.Add("Forma", "Forma");
            _gridPagamentos.Columns.Add("Valor", "Valor");
            var colRemoverPagto = new DataGridViewButtonColumn { Name = "Remover", HeaderText = "", Text = "X", UseColumnTextForButtonValue = true };
            _gridPagamentos.Columns.Add(colRemoverPagto);
            _gridPagamentos.Columns["Forma"].FillWeight = 50;
            _gridPagamentos.Columns["Valor"].FillWeight = 35;
            _gridPagamentos.Columns["Remover"].FillWeight = 15;
            _gridPagamentos.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == _gridPagamentos.Columns["Remover"].Index)
                {
                    _pagamentos.RemoveAt(e.RowIndex);
                    AtualizarGridPagamentos();
                }
            };
            t.Controls.Add(_gridPagamentos, 0, r++);

            _lblTotalPago = new Label { Text = "Total pago: R$ 0,00", AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
            Linha(_lblTotalPago);
            _lblFalta = new Label { Text = "", Font = Theme.FonteNegrito, AutoSize = true, Margin = new Padding(0, 0, 0, 14) };
            Linha(_lblFalta);

            var btnFinalizar = new BotaoAcao { Text = "FINALIZAR VENDA", AutoSize = false, Height = 52, Dock = DockStyle.Fill, Font = Theme.FonteSubtitulo, Margin = new Padding(0, 0, 0, 8) };
            btnFinalizar.Click += (s, e) => FinalizarVenda();
            Linha(btnFinalizar);

            var btnLimpar = new BotaoAcao(primario: false) { Text = "Cancelar venda atual", AutoSize = false, Height = 36, Dock = DockStyle.Fill };
            btnLimpar.Click += (s, e) => LimparVenda();
            Linha(btnLimpar);

            return scroll;
        }

        private void AdicionarPagamento()
        {
            if (_numValorPagamento.Value <= 0)
            {
                MessageBox.Show("Informe um valor maior que zero para adicionar essa forma de pagamento.",
                    "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var forma = (FormaPagamento)_cmbForma.SelectedIndex;
            _pagamentos.Add(new VendaPagamento { FormaPagamento = forma, Valor = _numValorPagamento.Value });
            AtualizarGridPagamentos();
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
        }

        private void AdicionarSelecionado()
        {
            if (_lstResultados.SelectedItem is ItemResultado item)
                AdicionarProduto(item.Produto, (int)_numQuantidadeAdicionar.Value);
            else
                MessageBox.Show("Busque e selecione um produto na lista antes de adicionar.",
                    "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void AdicionarProduto(Produto produto, int quantidadeAdicionar)
        {
            var existente = _itens.FirstOrDefault(i => i.ProdutoId == produto.Id);
            int quantidadeAtualNoCarrinho = existente?.Quantidade ?? 0;
            int quantidadeFinal = quantidadeAtualNoCarrinho + quantidadeAdicionar;

            if (quantidadeFinal > produto.QuantidadeEstoque)
            {
                MessageBox.Show($"Estoque insuficiente para \"{produto.Nome}\" (disponível: {produto.QuantidadeEstoque}, já na venda: {quantidadeAtualNoCarrinho}).",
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

            if (nomeColuna == "Quantidade")
            {
                var texto = _gridItens.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();
                if (!int.TryParse(texto, out var novaQuantidade) || novaQuantidade <= 0)
                {
                    AtualizarGridItens();
                    return;
                }

                var produto = _produtoRepo.ObterPorId(item.ProdutoId.Value);
                if (novaQuantidade > produto.QuantidadeEstoque)
                {
                    MessageBox.Show($"Estoque disponível para \"{item.NomeProduto}\": {produto.QuantidadeEstoque}.",
                        "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    novaQuantidade = produto.QuantidadeEstoque;
                }
                item.Quantidade = novaQuantidade;
            }
            else if (nomeColuna == "PrecoUnitario")
            {
                var texto = _gridItens.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();
                if (!decimal.TryParse(texto, out var novoPreco) || novoPreco < 0)
                {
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
                int linha = _gridItens.Rows.Add(item.CodigoProduto, item.NomeProduto, item.Quantidade, item.PrecoUnitario.ToString("0.00"), $"R$ {item.Subtotal:0.00}");

                if (_precoCatalogo.TryGetValue(item, out var precoCatalogo))
                {
                    var celaPreco = _gridItens.Rows[linha].Cells["PrecoUnitario"];
                    if (item.PrecoUnitario < precoCatalogo) celaPreco.Style.ForeColor = Theme.Vermelho;
                    else if (item.PrecoUnitario > precoCatalogo) celaPreco.Style.ForeColor = Theme.Verde;
                }
            }

            var total = _itens.Sum(i => i.Subtotal);
            _lblTotal.Text = $"Total: R$ {total:0.00}";
            AtualizarGridPagamentos();
        }

        private void AtualizarGridPagamentos()
        {
            _gridPagamentos.Rows.Clear();
            foreach (var p in _pagamentos)
                _gridPagamentos.Rows.Add(p.FormaPagamento.Descricao(), $"R$ {p.Valor:0.00}");

            var total = _itens.Sum(i => i.Subtotal);
            var pago = _pagamentos.Sum(p => p.Valor);
            var falta = total - pago;

            _lblTotalPago.Text = $"Total pago: R$ {pago:0.00}";
            if (falta > 0.004m)
            {
                _lblFalta.Text = $"Falta pagar: R$ {falta:0.00}";
                _lblFalta.ForeColor = Theme.Vermelho;
            }
            else if (falta < -0.004m)
            {
                _lblFalta.Text = $"Troco/excedente: R$ {-falta:0.00}";
                _lblFalta.ForeColor = Theme.AmareloEscuro;
            }
            else
            {
                _lblFalta.Text = total > 0 ? "Pagamento completo ✔" : "";
                _lblFalta.ForeColor = Theme.Verde;
            }

            // Sugere automaticamente o valor que falta pagar, pra bastar clicar em
            // "Adicionar esta forma de pagamento" no caso comum de uma forma só.
            _numValorPagamento.Value = Math.Max(0, Math.Round(falta, 2));
        }

        private void FinalizarVenda()
        {
            if (_itens.Count == 0)
            {
                MessageBox.Show("Adicione ao menos um produto à venda antes de finalizar.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var totalItens = _itens.Sum(i => i.Subtotal);
            var totalPago = _pagamentos.Sum(p => p.Valor);
            if (Math.Abs(totalPago - totalItens) > 0.01m)
            {
                MessageBox.Show(
                    $"O pagamento ainda não bate com o total da venda.\n\nTotal da venda: R$ {totalItens:0.00}\nTotal pago: R$ {totalPago:0.00}\n\n" +
                    "Adicione a(s) forma(s) de pagamento que faltam (o campo \"Valor\" já sugere o valor que falta) e clique em \"Adicionar esta forma de pagamento\".",
                    "AG3 — Pagamento incompleto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var venda = new Venda
            {
                ClienteNome = string.IsNullOrWhiteSpace(_txtCliente.Text) ? null : _txtCliente.Text.Trim(),
                Itens = _itens.ToList(),
                Pagamentos = _pagamentos.ToList()
            };

            try
            {
                var vendaGravada = _vendaService.FinalizarVenda(venda);
                MessageBox.Show($"Venda nº {vendaGravada.NumeroVenda} registrada com sucesso!\nEstoque atualizado.", "AG3",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                PerguntarEEmitirRecibo(vendaGravada);
                LimparVenda();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "AG3 — Não foi possível concluir a venda",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void PerguntarEEmitirRecibo(Venda venda)
        {
            var resposta = MessageBox.Show("EMITIR RECIBO DO CLIENTE?\n\nO arquivo é salvo na pasta Downloads para você encaminhar ao cliente depois.",
                "AG3", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (resposta != DialogResult.Yes) return;

            try
            {
                var loja = new ConfiguracaoRepository().ObterLojaConfig();
                var pastaDownloads = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Recibos AG3");
                var caminho = new ReciboPdfService().GerarArquivo(venda, loja, pastaDownloads, MainForm.CaminhoLogo);

                MessageBox.Show("Recibo salvo em:\n" + caminho, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("A venda foi registrada, mas houve um erro ao gerar o recibo em PDF:\n" + ex.Message,
                    "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void LimparVenda()
        {
            _itens.Clear();
            _precoCatalogo.Clear();
            _pagamentos.Clear();
            _txtCliente.Clear();
            AtualizarGridItens();
        }

        public void AtualizarDados() => LimparVenda();

        private class ItemResultado
        {
            public Produto Produto { get; }
            public ItemResultado(Produto produto) => Produto = produto;
            public override string ToString() => $"{Produto.Codigo} — {Produto.Nome} ({Produto.Tamanho}) — R$ {Produto.PrecoVenda:0.00} — estoque: {Produto.QuantidadeEstoque}";
        }
    }
}
