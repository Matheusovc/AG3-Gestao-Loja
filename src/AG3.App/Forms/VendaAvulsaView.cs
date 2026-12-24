using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data.Services;

namespace AG3.App.Forms
{
    /// <summary>
    /// Venda de itens que NÃO estão cadastrados no estoque. O funcionário digita nome,
    /// quantidade e preço na hora. A venda é registrada normalmente (entra no caixa,
    /// histórico e relatórios) mas não movimenta estoque, pois não há produto ligado.
    /// </summary>
    public class VendaAvulsaView : TelaBase, IAtualizavel
    {
        private readonly VendaService _vendaService = new VendaService();

        private TextBox _txtDescricao;
        private NumericUpDown _numQtd, _numPreco, _numCusto;
        private DataGridView _gridItens;
        private TextBox _txtCliente;
        private PainelPagamento _pagamento;
        private Label _lblTotal;

        private readonly List<VendaItem> _itens = new List<VendaItem>();

        public VendaAvulsaView()
        {
            Dock = DockStyle.Fill;
            MontarLayout();
        }

        private void MontarLayout()
        {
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
            var cabecalho = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 2) };
            cabecalho.Controls.Add(new Label { Text = "Venda sem cadastro", Font = Theme.FonteTitulo, AutoSize = true, Margin = new Padding(0, 0, 16, 0) });
            cabecalho.Controls.Add(new Label { Text = "Atalhos:  F2 nova descrição  ·  F12 finalizar venda", ForeColor = Theme.TextoSecundario, AutoSize = true, Margin = new Padding(0, 10, 0, 0) });
            t.Controls.Add(cabecalho, 0, r++);

            LinhaAuto();
            t.Controls.Add(new Label
            {
                Text = "Para vender algo que ainda não está no estoque. Não altera o estoque.",
                ForeColor = Theme.TextoSecundario,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            }, 0, r++);

            // Entrada manual do item: rótulos em cima, campos embaixo, cada um em sua coluna.
            LinhaAuto();
            var entrada = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 2, Margin = new Padding(0, 0, 0, 10) };
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            entrada.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            entrada.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            entrada.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            entrada.Controls.Add(new Label { Text = "Descrição do produto:", AutoSize = true, Margin = new Padding(0, 0, 8, 2) }, 0, 0);
            entrada.Controls.Add(new Label { Text = "Qtd:", AutoSize = true, Margin = new Padding(0, 0, 8, 2) }, 1, 0);
            entrada.Controls.Add(new Label { Text = "Preço venda R$:", AutoSize = true, Margin = new Padding(0, 0, 8, 2) }, 2, 0);
            entrada.Controls.Add(new Label { Text = "Custo R$ (opc.):", AutoSize = true, Margin = new Padding(0, 0, 0, 2) }, 3, 0);

            _txtDescricao = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), MaxLength = VendaService.TamanhoMaximoNome };
            _numQtd = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 1, Maximum = 99999, Value = 1, Margin = new Padding(0, 0, 8, 0) };
            _numPreco = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 999999, DecimalPlaces = 2, ThousandsSeparator = true, Margin = new Padding(0, 0, 8, 0) };
            _numCusto = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 999999, DecimalPlaces = 2, ThousandsSeparator = true, Margin = new Padding(0) };
            foreach (Control c in new Control[] { _txtDescricao, _numQtd, _numPreco, _numCusto })
                c.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AdicionarItem(); e.SuppressKeyPress = true; } };
            entrada.Controls.Add(_txtDescricao, 0, 1);
            entrada.Controls.Add(_numQtd, 1, 1);
            entrada.Controls.Add(_numPreco, 2, 1);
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
            _gridItens.Columns.Add(new DataGridViewButtonColumn { Name = "Remover", HeaderText = "", Text = "Remover", UseColumnTextForButtonValue = true });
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
            if (keyData == Keys.F2) { _txtDescricao.Focus(); _txtDescricao.SelectAll(); return true; }
            if (keyData == Keys.F12) { FinalizarVenda(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void AdicionarItem()
        {
            var descricao = _txtDescricao.Text.Trim();
            if (descricao.Length == 0)
            {
                MessageBox.Show(FindForm(), "Digite a descrição do produto.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtDescricao.Focus();
                return;
            }
            if (_numPreco.Value <= 0)
            {
                MessageBox.Show(FindForm(), "Informe o preço de venda (maior que zero).", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _numPreco.Focus();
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

        private void AtualizarGridItens()
        {
            _gridItens.Rows.Clear();
            foreach (var item in _itens)
                _gridItens.Rows.Add(item.NomeProduto, item.Quantidade, item.PrecoUnitario.ToString("N2"), $"R$ {item.Subtotal:N2}");
            _gridItens.ClearSelection();

            var total = _itens.Sum(i => i.Subtotal);
            _lblTotal.Text = $"Total: R$ {total:N2}";
            _pagamento.TotalVenda = total;
        }

        private void FinalizarVenda()
        {
            if (_itens.Count == 0)
            {
                MessageBox.Show(FindForm(), "Adicione ao menos um item à venda antes de finalizar.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MessageBox.Show(FindForm(), $"Venda nº {vendaGravada.NumeroVenda} registrada com sucesso!" +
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
            _txtCliente.Clear();
            _pagamento.Limpar();
            AtualizarGridItens();
            _txtDescricao.Focus();
        }

        // Mantém a venda em andamento ao sair e voltar para esta tela.
        public void AtualizarDados() => _txtDescricao.Focus();
    }
}
