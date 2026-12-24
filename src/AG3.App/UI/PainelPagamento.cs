using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AG3.Core.Models;

namespace AG3.App.UI
{
    /// <summary>
    /// Painel de pagamento usado na Nova Venda, na Venda sem Cadastro e na edição de venda.
    /// - Forma escolhida em 1 clique (botões grandes em vez de lista suspensa).
    /// - "Parcelas" só aparece quando a forma é Cartão de Crédito (1x = à vista, até 12x).
    /// - O campo Valor já vem com o que falta pagar.
    /// - Aceita dinheiro a mais e calcula o troco (só dinheiro pode gerar troco).
    /// </summary>
    internal class PainelPagamento : TableLayoutPanel
    {
        private readonly Dictionary<FormaPagamento, Button> _botoesForma = new Dictionary<FormaPagamento, Button>();
        private readonly List<VendaPagamento> _pagamentos = new List<VendaPagamento>();
        private FormaPagamento _formaSelecionada = FormaPagamento.Dinheiro;
        private decimal _totalVenda;

        private Panel _linhaParcelas;
        private ComboBox _cmbParcelas;
        private NumericUpDown _numValor;
        private DataGridView _grid;
        private Label _lblTotalPago, _lblSituacao;

        public event EventHandler Alterado;

        /// <summary>Se falso (edição de venda), o total pago precisa bater exatamente com o total.</summary>
        public bool PermitirTroco { get; set; } = true;

        public decimal TotalVenda
        {
            get => _totalVenda;
            set { _totalVenda = value; Atualizar(); }
        }

        public IReadOnlyList<VendaPagamento> Pagamentos => _pagamentos;

        public PainelPagamento()
        {
            ColumnCount = 1;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Top;
            BackColor = Theme.FundoConteudo;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Montar();
            SelecionarForma(FormaPagamento.Dinheiro);
        }

        private void Linha(Control c, int alturaFixa = 0)
        {
            RowStyles.Add(alturaFixa > 0 ? new RowStyle(SizeType.Absolute, alturaFixa) : new RowStyle(SizeType.AutoSize));
            Controls.Add(c, 0, RowStyles.Count - 1);
        }

        private void Montar()
        {
            Linha(new Label { Text = "Forma de pagamento", Font = Theme.FonteSubtitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 6) });

            var grade = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 8) };
            grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var formas = new[] { FormaPagamento.Dinheiro, FormaPagamento.Pix, FormaPagamento.CartaoDebito, FormaPagamento.CartaoCredito };
            string[] rotulos = { "Dinheiro", "Pix", "Débito", "Crédito" };
            for (int i = 0; i < formas.Length; i++)
            {
                var forma = formas[i];
                var b = new BotaoAcao(primario: false)
                {
                    Text = rotulos[i],
                    AutoSize = false,
                    Dock = DockStyle.Fill,
                    Height = 40,
                    Margin = new Padding(i % 2 == 0 ? 0 : 3, 0, i % 2 == 0 ? 3 : 0, 6)
                };
                b.Click += (s, e) => SelecionarForma(forma);
                _botoesForma[forma] = b;
                grade.Controls.Add(b, i % 2, i / 2);
            }
            Linha(grade);

            _linhaParcelas = new Panel { Dock = DockStyle.Fill, Height = 56, Margin = new Padding(0, 0, 0, 4) };
            var lblParcelas = new Label { Text = "Parcelas no crédito:", AutoSize = true, Location = new Point(0, 0) };
            _cmbParcelas = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(0, 20), Width = 200, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            _cmbParcelas.Items.Add("1x (à vista)");
            for (int i = 2; i <= VendaPagamento.ParcelasMaximas; i++) _cmbParcelas.Items.Add($"{i}x (parcelado)");
            _cmbParcelas.SelectedIndex = 0;
            _linhaParcelas.Controls.Add(lblParcelas);
            _linhaParcelas.Controls.Add(_cmbParcelas);
            _linhaParcelas.Resize += (s, e) => _cmbParcelas.Width = Math.Max(80, _linhaParcelas.ClientSize.Width);
            Linha(_linhaParcelas);

            Linha(new Label { Text = "Valor (R$):", AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            _numValor = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 999999, DecimalPlaces = 2, ThousandsSeparator = true, Margin = new Padding(0, 0, 0, 8) };
            _numValor.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AdicionarPagamento(); e.SuppressKeyPress = true; } };
            Linha(_numValor);

            var btnAdd = new BotaoAcao { Text = "Adicionar pagamento", AutoSize = false, Height = 38, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
            btnAdd.Click += (s, e) => AdicionarPagamento();
            Linha(btnAdd);

            Linha(new Label { Text = "Pagamentos adicionados:", AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
            _grid = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            GridEstilo.Aplicar(_grid);
            _grid.Columns.Add("Forma", "Forma");
            _grid.Columns.Add("Valor", "Valor");
            _grid.Columns.Add(new DataGridViewButtonColumn { Name = "Remover", HeaderText = "", Text = "X", UseColumnTextForButtonValue = true });
            _grid.Columns["Forma"].FillWeight = 58;
            _grid.Columns["Valor"].FillWeight = 30;
            _grid.Columns["Remover"].FillWeight = 12;
            _grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _pagamentos.Count && e.ColumnIndex == _grid.Columns["Remover"].Index)
                {
                    _pagamentos.RemoveAt(e.RowIndex);
                    Atualizar();
                }
            };
            Linha(_grid, 112);

            _lblTotalPago = new Label { Text = "Total pago: R$ 0,00", AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
            Linha(_lblTotalPago);
            _lblSituacao = new Label { Text = "", Font = Theme.FonteNegrito, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
            Linha(_lblSituacao);
        }

        private void SelecionarForma(FormaPagamento forma)
        {
            _formaSelecionada = forma;
            foreach (var par in _botoesForma)
            {
                bool sel = par.Key == forma;
                par.Value.BackColor = sel ? Theme.Amarelo : Theme.Branco;
                par.Value.FlatAppearance.BorderSize = sel ? 0 : 1;
            }
            _linhaParcelas.Visible = forma == FormaPagamento.CartaoCredito;
            if (forma != FormaPagamento.CartaoCredito) _cmbParcelas.SelectedIndex = 0;
            _numValor.Focus();
            _numValor.Select(0, _numValor.Text.Length);
        }

        private decimal Falta => _totalVenda - _pagamentos.Sum(p => p.Valor);

        private void AdicionarPagamento()
        {
            var valor = Math.Round(_numValor.Value, 2);
            if (valor <= 0)
            {
                Aviso("Informe um valor maior que zero.");
                return;
            }
            if (_totalVenda <= 0)
            {
                Aviso("Adicione os produtos da venda antes do pagamento.");
                return;
            }
            // Só dinheiro pode passar do valor que falta (gera troco). Pix/cartão, não.
            if (_formaSelecionada != FormaPagamento.Dinheiro && valor > Falta + 0.004m)
            {
                Aviso($"Com {_formaSelecionada.Descricao()} o valor não pode passar do que falta pagar (R$ {Math.Max(0, Falta):N2}).\nTroco só existe em dinheiro.");
                return;
            }
            if (!PermitirTroco && valor > Falta + 0.004m)
            {
                Aviso($"O valor passa do que falta pagar (R$ {Math.Max(0, Falta):N2}).");
                return;
            }

            _pagamentos.Add(new VendaPagamento
            {
                FormaPagamento = _formaSelecionada,
                Valor = valor,
                Parcelas = _formaSelecionada == FormaPagamento.CartaoCredito ? _cmbParcelas.SelectedIndex + 1 : 1
            });
            Atualizar();
        }

        public void Limpar()
        {
            _pagamentos.Clear();
            SelecionarForma(FormaPagamento.Dinheiro);
            Atualizar();
        }

        public void Carregar(IEnumerable<VendaPagamento> pagamentos)
        {
            _pagamentos.Clear();
            foreach (var p in pagamentos)
                _pagamentos.Add(new VendaPagamento { FormaPagamento = p.FormaPagamento, Valor = p.Valor, Parcelas = p.Parcelas });
            Atualizar();
        }

        private void Atualizar()
        {
            _grid.Rows.Clear();
            foreach (var p in _pagamentos)
                _grid.Rows.Add(p.DescricaoCompleta, $"R$ {p.Valor:N2}");
            _grid.ClearSelection();

            var pago = _pagamentos.Sum(p => p.Valor);
            var falta = _totalVenda - pago;
            _lblTotalPago.Text = $"Total pago: R$ {pago:N2}";

            if (_totalVenda <= 0 && _pagamentos.Count == 0)
            {
                _lblSituacao.Text = "";
            }
            else if (falta > 0.004m)
            {
                _lblSituacao.Text = $"Falta pagar: R$ {falta:N2}";
                _lblSituacao.ForeColor = Theme.Vermelho;
            }
            else if (falta < -0.004m)
            {
                bool trocoValido = PermitirTroco && -falta <= _pagamentos.Where(p => p.FormaPagamento == FormaPagamento.Dinheiro).Sum(p => p.Valor) + 0.004m;
                _lblSituacao.Text = trocoValido ? $"Troco: R$ {-falta:N2}" : $"Pago a mais: R$ {-falta:N2}";
                _lblSituacao.ForeColor = trocoValido ? Theme.Verde : Theme.Vermelho;
            }
            else
            {
                _lblSituacao.Text = "Pagamento completo";
                _lblSituacao.ForeColor = Theme.Verde;
            }

            _numValor.Value = Math.Min(_numValor.Maximum, Math.Max(0, Math.Round(falta, 2)));
            Alterado?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Devolve os pagamentos prontos para gravar. Se houver dinheiro a mais, desconta o
        /// troco do(s) pagamento(s) em dinheiro — assim o caixa registra o que realmente ficou.
        /// </summary>
        public bool TentarObterPagamentosFinais(out List<VendaPagamento> finais, out decimal troco, out string erro)
        {
            finais = null; troco = 0; erro = null;
            if (_pagamentos.Count == 0)
            {
                erro = "Adicione a forma de pagamento (o campo \"Valor\" já sugere o valor da venda) e clique em \"Adicionar pagamento\".";
                return false;
            }

            var lista = _pagamentos.Select(p => new VendaPagamento { FormaPagamento = p.FormaPagamento, Valor = p.Valor, Parcelas = p.Parcelas }).ToList();
            var excesso = lista.Sum(p => p.Valor) - _totalVenda;

            if (excesso < -0.01m)
            {
                erro = $"Ainda falta pagar R$ {-excesso:N2}.";
                return false;
            }
            if (excesso > 0.01m)
            {
                var emDinheiro = lista.Where(p => p.FormaPagamento == FormaPagamento.Dinheiro).Sum(p => p.Valor);
                if (!PermitirTroco || excesso > emDinheiro + 0.004m)
                {
                    erro = $"O valor pago passa do total em R$ {excesso:N2}. Remova ou corrija um pagamento (troco só em dinheiro).";
                    return false;
                }
                troco = excesso;
                var restante = excesso;
                for (int i = lista.Count - 1; i >= 0 && restante > 0; i--)
                {
                    if (lista[i].FormaPagamento != FormaPagamento.Dinheiro) continue;
                    var desconto = Math.Min(lista[i].Valor, restante);
                    lista[i].Valor -= desconto;
                    restante -= desconto;
                }
                lista.RemoveAll(p => p.Valor <= 0);
            }
            finais = lista;
            return true;
        }

        private void Aviso(string msg) => MessageBox.Show(FindForm(), msg, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
