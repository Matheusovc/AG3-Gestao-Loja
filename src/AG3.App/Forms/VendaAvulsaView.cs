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
    /// <summary>
    /// Venda de itens que NÃO estão cadastrados no estoque. O funcionário digita nome,
    /// quantidade e preço na hora. A venda é registrada normalmente (entra no caixa,
    /// histórico e relatórios) mas não movimenta estoque, pois não há produto ligado.
    /// </summary>
    public class VendaAvulsaView : UserControl, IAtualizavel
    {
        private readonly VendaService _vendaService = new VendaService();

        private TextBox _txtDescricao;
        private NumericUpDown _numQtd, _numPreco, _numCusto;
        private DataGridView _gridItens;
        private DataGridView _gridPagamentos;
        private TextBox _txtCliente;
        private ComboBox _cmbForma;
        private NumericUpDown _numValorPagamento;
        private Label _lblTotal, _lblTotalPago, _lblFalta;

        private readonly List<VendaItem> _itens = new List<VendaItem>();
        private readonly List<VendaPagamento> _pagamentos = new List<VendaPagamento>();

        public VendaAvulsaView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            MontarLayout();
        }

        private void MontarLayout()
        {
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
            t.Controls.Add(new Label { Text = "Venda sem cadastro", Font = Theme.FonteTitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label
            {
                Text = "Para vender algo que ainda não está no estoque. Não altera o estoque.",
                ForeColor = Theme.TextoSecundario,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            }, 0, r++);

            // Painel de entrada manual do item
            LinhaAuto();
            var entrada = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, Margin = new Padding(0, 0, 0, 12) };
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));

            entrada.Controls.Add(new Label { Text = "Descrição do produto:", AutoSize = true, Margin = new Padding(0, 0, 0, 2) }, 0, 0);
            entrada.Controls.Add(new Label { Text = "Qtd:", AutoSize = true, Margin = new Padding(0, 0, 0, 2) }, 1, 0);
            entrada.Controls.Add(new Label { Text = "Preço venda R$:", AutoSize = true, Margin = new Padding(0, 0, 0, 2) }, 2, 0);
            entrada.Controls.Add(new Label { Text = "Custo R$ (opc.):", AutoSize = true, Margin = new Padding(0, 0, 0, 2) }, 3, 0);

            _txtDescricao = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
            _txtDescricao.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AdicionarItem(); e.SuppressKeyPress = true; } };
            entrada.Controls.Add(_txtDescricao, 0, 1);
            _numQtd = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 1, Maximum = 99999, Value = 1, Margin = new Padding(0, 0, 8, 0) };
            entrada.Controls.Add(_numQtd, 1, 1);
            _numPreco = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 999999, DecimalPlaces = 2, Margin = new Padding(0, 0, 8, 0) };
            entrada.Controls.Add(_numPreco, 2, 1);
            _numCusto = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 999999, DecimalPlaces = 2 };
            entrada.Controls.Add(_numCusto, 3, 1);
            t.Controls.Add(entrada, 0, r++);

            LinhaAuto();
            var btnAdicionar = new BotaoAcao { Text = "Adicionar item à venda", AutoSize = false, Height = 38, Width = 230, Margin = new Padding(0, 0, 0, 14) };
            btnAdicionar.Click += (s, e) => AdicionarItem();
            t.Controls.Add(btnAdicionar, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label { Text = "Itens da venda:", Font = Theme.FonteSubtitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, r++);

            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _gridItens = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            GridEstilo.Aplicar(_gridItens);
            _gridItens.Columns.Add("Nome", "Produto");
            _gridItens.Columns.Add("Qtd", "Qtd");
            _gridItens.Columns.Add("Preco", "Preço R$");
            _gridItens.Columns.Add("Subtotal", "Subtotal");
            var colRemover = new DataGridViewButtonColumn { Name = "Remover", HeaderText = "", Text = "Remover", UseColumnTextForButtonValue = true };
            _gridItens.Columns.Add(colRemover);
            _gridItens.Columns["Nome"].FillWeight = 42;
            _gridItens.Columns["Qtd"].FillWeight = 10;
            _gridItens.Columns["Preco"].FillWeight = 15;
            _gridItens.Columns["Subtotal"].FillWeight = 16;
            _gridItens.Columns["Remover"].FillWeight = 17;
            _gridItens.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == _gridItens.Columns["Remover"].Index && e.RowIndex < _itens.Count)
                {
                    _itens.RemoveAt(e.RowIndex);
                    AtualizarGridItens();
                }
            };
            t.Controls.Add(_gridItens, 0, r++);

            LinhaAuto();
            _lblTotal = new Label { Text = "Total: R$ 0,00", Font = Theme.FonteGrande, AutoSize = true };
            t.Controls.Add(_lblTotal, 0, r++);

            return t;
        }

        private Control MontarColunaDireita()
        {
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

        private void AdicionarItem()
        {
            var descricao = _txtDescricao.Text.Trim();
            if (descricao.Length == 0)
            {
                MessageBox.Show("Digite a descrição do produto.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_numPreco.Value <= 0)
            {
                MessageBox.Show("Informe o preço de venda (maior que zero).", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _itens.Add(new VendaItem
            {
                ProdutoId = null,          // sem cadastro: não liga a nenhum produto do estoque
                CodigoProduto = "",        // sem código
                NomeProduto = descricao,
                Quantidade = (int)_numQtd.Value,
                PrecoUnitario = _numPreco.Value,
                PrecoCustoUnitario = _numCusto.Value
            });

            _txtDescricao.Clear();
            _numQtd.Value = 1;
            _numPreco.Value = 0;
            _numCusto.Value = 0;
            _txtDescricao.Focus();
            AtualizarGridItens();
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

        private void AtualizarGridItens()
        {
            _gridItens.Rows.Clear();
            foreach (var item in _itens)
                _gridItens.Rows.Add(item.NomeProduto, item.Quantidade, item.PrecoUnitario.ToString("0.00"), $"R$ {item.Subtotal:0.00}");

            _lblTotal.Text = $"Total: R$ {_itens.Sum(i => i.Subtotal):0.00}";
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
            if (falta > 0.004m) { _lblFalta.Text = $"Falta pagar: R$ {falta:0.00}"; _lblFalta.ForeColor = Theme.Vermelho; }
            else if (falta < -0.004m) { _lblFalta.Text = $"Troco/excedente: R$ {-falta:0.00}"; _lblFalta.ForeColor = Theme.AmareloEscuro; }
            else { _lblFalta.Text = total > 0 ? "Pagamento completo ✔" : ""; _lblFalta.ForeColor = Theme.Verde; }

            _numValorPagamento.Value = Math.Max(0, Math.Round(falta, 2));
        }

        private void FinalizarVenda()
        {
            if (_itens.Count == 0)
            {
                MessageBox.Show("Adicione ao menos um item à venda antes de finalizar.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MessageBox.Show($"Venda nº {vendaGravada.NumeroVenda} registrada com sucesso!", "AG3",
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
            _pagamentos.Clear();
            _txtCliente.Clear();
            AtualizarGridItens();
        }

        public void AtualizarDados() => LimparVenda();
    }
}
