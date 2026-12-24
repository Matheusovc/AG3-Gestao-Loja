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
    public class ProdutoCadastroForm : JanelaBase
    {
        private readonly EstoqueService _service = new EstoqueService();
        private readonly Produto _produtoExistente;

        private ComboBox _cmbMarca, _cmbCategoria, _cmbModelo;
        private TextBox _txtTamanho, _txtCor, _txtNome;
        private NumericUpDown _numCusto, _numVenda, _numEstoque, _numMinimo;
        private CheckBox _chkAtivo;
        private Label _lblCodigoPreview;
        private Panel _painelCampos;

        public ProdutoCadastroForm(Produto produtoExistente)
        {
            _produtoExistente = produtoExistente;
            Text = produtoExistente == null ? "Novo Produto" : "Editar Produto";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(480, 620);
            MinimumSize = new Size(480, 420);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.Branco;
            Font = Theme.FonteBase;

            // Os campos ficam num painel rolável, e os botões Salvar/Cancelar numa barra
            // fixa embaixo — assim, em telas menores ou com fonte maior (DPI), os botões
            // nunca ficam escondidos fora da área visível da janela.
            _painelCampos = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Branco };
            Controls.Add(_painelCampos);

            var painelBotoes = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Theme.Branco };
            Controls.Add(painelBotoes);

            var btnSalvar = new BotaoAcao { Text = "Salvar", Location = new Point(16, 10) };
            btnSalvar.Click += (s, e) => Salvar();
            painelBotoes.Controls.Add(btnSalvar);

            var btnCancelar = new BotaoAcao(primario: false) { Text = "Cancelar", Location = new Point(150, 10), DialogResult = DialogResult.Cancel };
            painelBotoes.Controls.Add(btnCancelar);

            MontarLayout();
            CarregarMarcas();

            if (produtoExistente != null)
                PreencherParaEdicao(produtoExistente);
        }

        private void MontarLayout()
        {
            int y = 16;
            const int alturaLinha = 54;

            _cmbMarca = CampoCombo("Marca", ref y, alturaLinha, NovaMarca);
            _cmbCategoria = CampoCombo("Categoria", ref y, alturaLinha, NovaCategoria);
            _cmbModelo = CampoCombo("Modelo", ref y, alturaLinha, NovoModelo);

            _cmbMarca.SelectedIndexChanged += (s, e) => CarregarCategorias();
            _cmbCategoria.SelectedIndexChanged += (s, e) => CarregarModelos();
            _cmbModelo.SelectedIndexChanged += (s, e) => AtualizarPreviewCodigo();

            _txtTamanho = CampoTexto("Tamanho (ex.: 38, P, M, G)", ref y, alturaLinha);
            _txtTamanho.TextChanged += (s, e) => AtualizarPreviewCodigo();
            _txtCor = CampoTexto("Cor (opcional)", ref y, alturaLinha);
            _txtNome = CampoTexto("Nome do produto", ref y, alturaLinha);

            _lblCodigoPreview = new Label
            {
                Text = "Código: —",
                ForeColor = Theme.TextoSecundario,
                AutoSize = true,
                Location = new Point(16, y)
            };
            _painelCampos.Controls.Add(_lblCodigoPreview);
            y += 30;

            _numCusto = CampoNumerico("Preço de custo (R$)", ref y, alturaLinha, 0, 999999, 2);
            _numVenda = CampoNumerico("Preço de venda (R$)", ref y, alturaLinha, 0, 999999, 2);
            _numEstoque = CampoNumerico("Quantidade em estoque", ref y, alturaLinha, 0, 999999, 0);
            _numMinimo = CampoNumerico("Estoque mínimo (alerta)", ref y, alturaLinha, 0, 999999, 0);
            _numMinimo.Value = 2;

            _chkAtivo = new CheckBox { Text = "Produto ativo", AutoSize = true, Checked = true, Location = new Point(16, y) };
            _painelCampos.Controls.Add(_chkAtivo);
            y += 40;

            // Espaçador final, para sobrar uma margem visível abaixo do último campo ao rolar.
            _painelCampos.Controls.Add(new Panel { Location = new Point(0, y), Size = new Size(1, 1) });
        }

        private readonly List<Button> _botoesNovo = new List<Button>();

        private ComboBox CampoCombo(string rotulo, ref int y, int alturaLinha, Action aoClicarNovo)
        {
            _painelCampos.Controls.Add(new Label { Text = rotulo, AutoSize = true, Location = new Point(16, y), ForeColor = Theme.TextoSecundario });
            var combo = new ComboBox { Location = new Point(16, y + 18), Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            _painelCampos.Controls.Add(combo);

            // Cria marca/categoria/modelo aqui mesmo, sem precisar sair do cadastro.
            var novo = new Button
            {
                Text = "+ Nova",
                Location = new Point(324, y + 17),
                Size = new Size(92, combo.Height + 2),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Branco,
                ForeColor = Theme.Preto,
                Font = Theme.FonteNegrito,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            novo.FlatAppearance.BorderColor = Theme.Preto;
            novo.Click += (s, e) => aoClicarNovo();
            _painelCampos.Controls.Add(novo);
            _botoesNovo.Add(novo);

            y += alturaLinha;
            return combo;
        }

        private void NovaMarca()
        {
            var nome = Dialogo.PedirTexto(this, "Nova marca", "Nome da nova marca:");
            if (string.IsNullOrWhiteSpace(nome)) return;
            var marca = _service.CriarMarca(nome);
            CarregarMarcas();
            SelecionarPorId(_cmbMarca, marca.Id);
        }

        private void NovaCategoria()
        {
            if (!(_cmbMarca.SelectedItem is Marca marca)) { Avisar("Escolha (ou crie) a marca primeiro."); return; }
            var nome = Dialogo.PedirTexto(this, "Nova categoria", $"Nome da nova categoria da marca {marca.Nome}:");
            if (string.IsNullOrWhiteSpace(nome)) return;
            var categoria = _service.CriarCategoria(marca.Id, nome);
            CarregarCategorias();
            SelecionarPorId(_cmbCategoria, categoria.Id);
        }

        private void NovoModelo()
        {
            if (!(_cmbCategoria.SelectedItem is Categoria categoria)) { Avisar("Escolha (ou crie) a categoria primeiro."); return; }
            var nome = Dialogo.PedirTexto(this, "Novo modelo", $"Nome do novo modelo da categoria {categoria.Nome}:");
            if (string.IsNullOrWhiteSpace(nome)) return;
            var modelo = _service.CriarModelo(categoria.Id, nome);
            CarregarModelos();
            SelecionarPorId(_cmbModelo, modelo.Id);
        }

        private static void SelecionarPorId(ComboBox combo, int id)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                var item = combo.Items[i];
                var propId = item.GetType().GetProperty("Id");
                if (propId != null && (int)propId.GetValue(item) == id) { combo.SelectedIndex = i; return; }
            }
        }

        private TextBox CampoTexto(string rotulo, ref int y, int alturaLinha)
        {
            _painelCampos.Controls.Add(new Label { Text = rotulo, AutoSize = true, Location = new Point(16, y), ForeColor = Theme.TextoSecundario });
            var txt = new TextBox { Location = new Point(16, y + 18), Width = 400 };
            _painelCampos.Controls.Add(txt);
            y += alturaLinha;
            return txt;
        }

        private NumericUpDown CampoNumerico(string rotulo, ref int y, int alturaLinha, decimal min, decimal max, int casasDecimais)
        {
            _painelCampos.Controls.Add(new Label { Text = rotulo, AutoSize = true, Location = new Point(16, y), ForeColor = Theme.TextoSecundario });
            var num = new NumericUpDown
            {
                Location = new Point(16, y + 18),
                Width = 400,
                Minimum = min,
                Maximum = max,
                DecimalPlaces = casasDecimais,
                ThousandsSeparator = true
            };
            _painelCampos.Controls.Add(num);
            y += alturaLinha;
            return num;
        }

        private void CarregarMarcas()
        {
            var marcas = _service.ListarMarcas();
            _cmbMarca.DisplayMember = nameof(Marca.Nome);
            _cmbMarca.ValueMember = nameof(Marca.Id);
            _cmbMarca.DataSource = marcas;
        }

        private void CarregarCategorias()
        {
            if (_cmbMarca.SelectedItem is Marca marca)
            {
                _cmbCategoria.DisplayMember = nameof(Categoria.Nome);
                _cmbCategoria.ValueMember = nameof(Categoria.Id);
                _cmbCategoria.DataSource = _service.ListarCategorias(marca.Id);
            }
            else
            {
                _cmbCategoria.DataSource = null;
            }
            // Recarrega os modelos SEMPRE: se a nova marca não tiver categorias, o evento de
            // seleção não dispara e os modelos da marca anterior ficariam na lista.
            CarregarModelos();
        }

        private void CarregarModelos()
        {
            if (_cmbCategoria.SelectedItem is Categoria categoria)
            {
                _cmbModelo.DisplayMember = nameof(Modelo.Nome);
                _cmbModelo.ValueMember = nameof(Modelo.Id);
                _cmbModelo.DataSource = _service.ListarModelos(categoria.Id);
            }
            else
            {
                _cmbModelo.DataSource = null;
            }
            AtualizarPreviewCodigo();
        }

        private void AtualizarPreviewCodigo()
        {
            if (_cmbMarca.SelectedItem is Marca marca && _cmbCategoria.SelectedItem is Categoria categoria &&
                _cmbModelo.SelectedItem is Modelo modelo && !string.IsNullOrWhiteSpace(_txtTamanho.Text))
            {
                _lblCodigoPreview.Text = $"Código: {marca.Codigo}.{categoria.Codigo}.{modelo.Codigo}.{_txtTamanho.Text.Trim()}";
            }
            else
            {
                _lblCodigoPreview.Text = "Código: —";
            }
        }

        private void PreencherParaEdicao(Produto produto)
        {
            _txtNome.Text = produto.Nome;
            _txtTamanho.Text = produto.Tamanho;
            _txtCor.Text = produto.Cor;
            _numCusto.Value = produto.PrecoCusto;
            _numVenda.Value = produto.PrecoVenda;
            _numEstoque.Value = produto.QuantidadeEstoque;
            _numMinimo.Value = produto.EstoqueMinimo;
            _chkAtivo.Checked = produto.Ativo;
            _lblCodigoPreview.Text = "Código: " + produto.Codigo;

            // Em edição, a hierarquia/tamanho/cor que formam o código não podem mudar.
            _cmbMarca.Enabled = _cmbCategoria.Enabled = _cmbModelo.Enabled = false;
            foreach (var b in _botoesNovo) b.Enabled = false;
            _txtTamanho.Enabled = _txtCor.Enabled = false;
        }

        private void Salvar()
        {
            if (string.IsNullOrWhiteSpace(_txtNome.Text))
            {
                Avisar("Informe o nome do produto.");
                return;
            }

            if (_produtoExistente == null)
            {
                if (!(_cmbModelo.SelectedItem is Modelo modelo))
                {
                    Avisar("Selecione marca, categoria e modelo (cadastre-os em \"Marcas / Categorias / Modelos\" se necessário).");
                    return;
                }
                if (string.IsNullOrWhiteSpace(_txtTamanho.Text))
                {
                    Avisar("Informe o tamanho.");
                    return;
                }

                var novo = new Produto
                {
                    ModeloId = modelo.Id,
                    Tamanho = _txtTamanho.Text.Trim(),
                    Cor = string.IsNullOrWhiteSpace(_txtCor.Text) ? null : _txtCor.Text.Trim(),
                    Nome = _txtNome.Text.Trim(),
                    PrecoCusto = _numCusto.Value,
                    PrecoVenda = _numVenda.Value,
                    QuantidadeEstoque = (int)_numEstoque.Value,
                    EstoqueMinimo = (int)_numMinimo.Value,
                    Ativo = _chkAtivo.Checked
                };

                try
                {
                    _service.CadastrarProduto(novo);
                }
                catch (Exception ex)
                {
                    Avisar(ex.Message);
                    return;
                }
            }
            else
            {
                _produtoExistente.Nome = _txtNome.Text.Trim();
                _produtoExistente.PrecoCusto = _numCusto.Value;
                _produtoExistente.PrecoVenda = _numVenda.Value;
                _produtoExistente.EstoqueMinimo = (int)_numMinimo.Value;
                _produtoExistente.Ativo = _chkAtivo.Checked;
                _service.AtualizarProduto(_produtoExistente);

                var novaQuantidade = (int)_numEstoque.Value;
                if (novaQuantidade != _produtoExistente.QuantidadeEstoque)
                {
                    // Ajuste manual de estoque (ex.: inventário/correção), fora do fluxo de venda.
                    new Data.Repositories.ProdutoRepository().AjustarEstoque(_produtoExistente.Id, novaQuantidade);
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void Avisar(string mensagem) =>
            MessageBox.Show(mensagem, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
