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
    /// Correção de uma venda já registrada: nome e preço de cada item + pagamentos.
    /// Quantidade, produto e estoque não mudam. A gravação (com auditoria) e as regras
    /// (caixa fechado, validações, pagamento batendo com o total) ficam no VendaService.
    /// </summary>
    public class EditarVendaForm : JanelaBase
    {
        private readonly VendaService _service = new VendaService();
        private readonly Venda _venda;
        private readonly List<ItemEdicao> _itens;

        private DataGridView _grid;
        private Label _lblTotal;
        private PainelPagamento _pagamento;

        private class ItemEdicao
        {
            public int Id;
            public string Codigo, NomeOriginal, Nome;
            public int Quantidade;
            public decimal PrecoOriginal, Preco;
            public decimal Subtotal => Preco * Quantidade;
            public bool Alterado => Nome != NomeOriginal || Preco != PrecoOriginal;
        }

        public EditarVendaForm(Venda venda)
        {
            _venda = venda;
            _itens = venda.Itens.Select(i => new ItemEdicao
            {
                Id = i.Id,
                Codigo = string.IsNullOrWhiteSpace(i.CodigoProduto) ? "s/ cód." : i.CodigoProduto,
                NomeOriginal = i.NomeProduto,
                Nome = i.NomeProduto,
                Quantidade = i.Quantidade,
                PrecoOriginal = i.PrecoUnitario,
                Preco = i.PrecoUnitario
            }).ToList();

            Text = $"Corrigir venda nº {venda.NumeroVenda}";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1000, 660);
            MinimumSize = new Size(820, 560);
            BackColor = Theme.FundoConteudo;
            Font = Theme.FonteBase;
            ShowInTaskbar = false;
            MinimizeBox = false;
            KeyPreview = true;

            Montar();
            AtualizarGrid();
            _pagamento.Carregar(venda.Pagamentos);
            _pagamento.TotalVenda = _itens.Sum(i => i.Subtotal);
        }

        private void Montar()
        {
            var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(16), BackColor = Theme.FundoConteudo };
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
            raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(raiz);

            // ---- Esquerda: itens ----
            var esq = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.FundoConteudo };
            esq.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int r = 0;
            void Auto(Control c) { esq.RowStyles.Add(new RowStyle(SizeType.AutoSize)); esq.Controls.Add(c, 0, r++); }

            Auto(new Label { Text = $"Venda nº {_venda.NumeroVenda}", Font = Theme.FonteTitulo, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            Auto(new Label
            {
                Text = $"{_venda.DataHora:dd/MM/yyyy HH:mm}" + (string.IsNullOrWhiteSpace(_venda.ClienteNome) ? "" : $"   ·   Cliente: {_venda.ClienteNome}"),
                ForeColor = Theme.TextoSecundario, AutoSize = true, Margin = new Padding(0, 0, 0, 10)
            });
            Auto(new Label
            {
                Text = "Clique em \"Produto\" ou \"Preço R$\" para corrigir. A quantidade e o estoque não mudam.\nSe o total mudar, ajuste os pagamentos ao lado para bater com o novo total.",
                AutoSize = true, Margin = new Padding(0, 0, 0, 8)
            });

            esq.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _grid = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            GridEstilo.Aplicar(_grid);
            _grid.ReadOnly = false;
            _grid.Columns.Add("Codigo", "Código");
            _grid.Columns.Add("Nome", "Produto (editável)");
            _grid.Columns.Add("Qtd", "Qtd");
            _grid.Columns.Add("Preco", "Preço R$ (editável)");
            _grid.Columns.Add("Subtotal", "Subtotal");
            _grid.Columns["Codigo"].ReadOnly = true;
            _grid.Columns["Qtd"].ReadOnly = true;
            _grid.Columns["Subtotal"].ReadOnly = true;
            _grid.Columns["Codigo"].FillWeight = 16;
            _grid.Columns["Nome"].FillWeight = 40;
            _grid.Columns["Qtd"].FillWeight = 8;
            _grid.Columns["Preco"].FillWeight = 16;
            _grid.Columns["Subtotal"].FillWeight = 18;
            _grid.Columns["Nome"].DefaultCellStyle.BackColor = Color.FromArgb(255, 251, 230);
            _grid.Columns["Preco"].DefaultCellStyle.BackColor = Color.FromArgb(255, 251, 230);
            _grid.CellEndEdit += Grid_CellEndEdit;
            esq.Controls.Add(_grid, 0, r++);

            _lblTotal = new Label { Font = Theme.FonteGrande, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
            Auto(_lblTotal);

            var edicoes = _service.ListarEdicoes(_venda.Id);
            Auto(new Label { Text = edicoes.Count == 0 ? "Correções anteriores: nenhuma" : $"Correções anteriores ({edicoes.Count}):", AutoSize = true, ForeColor = Theme.TextoSecundario, Margin = new Padding(0, 0, 0, 2) });
            if (edicoes.Count > 0)
            {
                esq.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
                var historico = new TextBox
                {
                    Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                    BackColor = Theme.Branco,
                    Text = string.Join(Environment.NewLine, edicoes.Select(e => $"{e.DataHora:dd/MM/yyyy HH:mm} — {e.Descricao}"))
                };
                esq.Controls.Add(historico, 0, r++);
            }
            raiz.Controls.Add(esq, 0, 0);

            // ---- Direita: pagamentos + botões ----
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 0, 4, 0), BackColor = Theme.FundoConteudo };
            var dir = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Theme.FundoConteudo };
            dir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scroll.Controls.Add(dir);
            int rd = 0;
            void LinhaD(Control c) { dir.RowStyles.Add(new RowStyle(SizeType.AutoSize)); dir.Controls.Add(c, 0, rd++); }

            _pagamento = new PainelPagamento { PermitirTroco = false, Margin = new Padding(0) };
            LinhaD(_pagamento);

            var btnSalvar = new BotaoAcao { Text = "SALVAR CORREÇÃO", AutoSize = false, Height = 50, Dock = DockStyle.Fill, Font = Theme.FonteSubtitulo, Margin = new Padding(0, 0, 0, 8) };
            btnSalvar.Click += (s, e) => Salvar();
            LinhaD(btnSalvar);
            var btnCancelar = new BotaoAcao(primario: false) { Text = "Cancelar", AutoSize = false, Height = 36, Dock = DockStyle.Fill };
            btnCancelar.Click += (s, e) => Close();
            LinhaD(btnCancelar);
            raiz.Controls.Add(scroll, 1, 0);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && !_grid.IsCurrentCellInEditMode) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void Grid_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _itens.Count) return;
            var item = _itens[e.RowIndex];
            var texto = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();
            var coluna = _grid.Columns[e.ColumnIndex].Name;

            if (coluna == "Nome")
            {
                var nome = (texto ?? "").Trim();
                if (nome.Length == 0)
                    Aviso("O nome do produto não pode ficar vazio.");
                else if (nome.Length > VendaService.TamanhoMaximoNome)
                    Aviso($"O nome pode ter no máximo {VendaService.TamanhoMaximoNome} caracteres.");
                else
                    item.Nome = nome;
            }
            else if (coluna == "Preco")
            {
                if (!Formato.TentarLerValor(texto, out var preco) || preco <= 0)
                    Aviso("Preço inválido. Digite um valor maior que zero, por exemplo 134,90.");
                else if (preco > VendaService.PrecoMaximo)
                    Aviso($"Preço alto demais (máximo R$ {VendaService.PrecoMaximo:N2}).");
                else
                    item.Preco = Math.Round(preco, 2);
            }
            // Re-renderiza com BeginInvoke para não mexer na grade dentro do próprio evento de edição.
            BeginInvoke((Action)AtualizarGrid);
        }

        private void AtualizarGrid()
        {
            _grid.Rows.Clear();
            foreach (var i in _itens)
            {
                int linha = _grid.Rows.Add(i.Codigo, i.Nome, i.Quantidade, i.Preco.ToString("N2"), $"R$ {i.Subtotal:N2}");
                if (i.Alterado)
                    _grid.Rows[linha].DefaultCellStyle.ForeColor = Theme.AmareloEscuro;
            }
            _grid.ClearSelection();
            var total = _itens.Sum(i => i.Subtotal);
            var original = _venda.Itens.Sum(i => i.Subtotal);
            _lblTotal.Text = total == original ? $"Total: R$ {total:N2}" : $"Total: R$ {original:N2}  →  R$ {total:N2}";
            if (_pagamento != null) _pagamento.TotalVenda = total;
        }

        private void Salvar()
        {
            if (_grid.IsCurrentCellInEditMode) { _grid.EndEdit(); AtualizarGrid(); }

            if (!_pagamento.TentarObterPagamentosFinais(out var pagamentos, out _, out var erro))
            {
                Aviso(erro);
                return;
            }

            var total = _itens.Sum(i => i.Subtotal);
            var resumo = string.Join("\n", _itens.Where(i => i.Alterado).Select(i =>
                (i.Nome != i.NomeOriginal ? $"• \"{i.NomeOriginal}\" → \"{i.Nome}\"" : $"• {i.Nome}") +
                (i.Preco != i.PrecoOriginal ? $"  (R$ {i.PrecoOriginal:N2} → R$ {i.Preco:N2})" : "")));
            var confirmar = MessageBox.Show(this,
                $"Confirmar a correção da venda nº {_venda.NumeroVenda}?\n\n" +
                (resumo.Length > 0 ? resumo + "\n\n" : "") +
                $"Novo total: R$ {total:N2}\nPagamento: {string.Join(" + ", pagamentos.Select(p => $"{p.DescricaoCompleta} R$ {p.Valor:N2}"))}\n\n" +
                "A correção fica registrada no histórico desta venda.",
                "AG3 — Confirmar correção", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirmar != DialogResult.Yes) return;

            try
            {
                var alteracoes = _itens.Where(i => i.Alterado)
                    .Select(i => new AlteracaoItemVenda { VendaItemId = i.Id, NovoNome = i.Nome, NovoPrecoUnitario = i.Preco })
                    .ToList();
                _service.EditarVenda(_venda.Id, alteracoes, pagamentos);
                MessageBox.Show(this, $"Venda nº {_venda.NumeroVenda} corrigida com sucesso.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                // Validações e caixa fechado trazem mensagem pronta; qualquer outro erro é
                // mostrado também — a transação já garantiu que nada foi gravado pela metade.
                Aviso(ex.Message);
            }
        }

        private void Aviso(string msg) => MessageBox.Show(this, msg, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
