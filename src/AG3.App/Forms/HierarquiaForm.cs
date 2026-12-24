using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data.Services;

namespace AG3.App.Forms
{
    /// <summary>
    /// Cadastro da hierarquia Marca → Categoria → Modelo, com o código de cada nível
    /// sugerido automaticamente (próximo número livre). Permite corrigir o nome (caso
    /// tenha sido digitado errado) ou excluir, quando não houver nada cadastrado abaixo.
    /// </summary>
    public class HierarquiaForm : JanelaBase
    {
        private readonly EstoqueService _service = new EstoqueService();

        private ListBox _lstMarcas;
        private ListBox _lstCategorias;
        private ListBox _lstModelos;

        public HierarquiaForm()
        {
            Text = "Marcas / Categorias / Modelos";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(820, 580);
            MinimumSize = new Size(760, 520);
            BackColor = Theme.FundoConteudo;
            Font = Theme.FonteBase;

            var coluna1 = CriarColuna("Marcas", out _lstMarcas, out var btnNovaMarca, out var btnRenomearMarca, out var btnExcluirMarca, 0);
            var coluna2 = CriarColuna("Categorias", out _lstCategorias, out var btnNovaCategoria, out var btnRenomearCategoria, out var btnExcluirCategoria, 1);
            var coluna3 = CriarColuna("Modelos", out _lstModelos, out var btnNovoModelo, out var btnRenomearModelo, out var btnExcluirModelo, 2);

            Controls.Add(coluna1);
            Controls.Add(coluna2);
            Controls.Add(coluna3);

            btnNovaMarca.Click += (s, e) => NovoItem("Nova marca", nome => _service.CriarMarca(nome), CarregarMarcas);
            btnRenomearMarca.Click += (s, e) => RenomearItem(_lstMarcas, "marca", (id, nome) => _service.RenomearMarca(id, nome), CarregarMarcas);
            btnExcluirMarca.Click += (s, e) => ExcluirItem(_lstMarcas, "marca", id => _service.ExcluirMarca(id), CarregarMarcas);

            btnNovaCategoria.Click += (s, e) =>
            {
                var marca = Selecionado<Marca>(_lstMarcas);
                if (marca == null) { Avisar("Selecione uma marca."); return; }
                NovoItem("Nova categoria", nome => _service.CriarCategoria(marca.Id, nome), () => CarregarCategorias(marca.Id));
            };
            btnRenomearCategoria.Click += (s, e) => RenomearItem(_lstCategorias, "categoria", (id, nome) => _service.RenomearCategoria(id, nome),
                () => CarregarCategorias(Selecionado<Marca>(_lstMarcas)?.Id ?? 0));
            btnExcluirCategoria.Click += (s, e) => ExcluirItem(_lstCategorias, "categoria", id => _service.ExcluirCategoria(id),
                () => CarregarCategorias(Selecionado<Marca>(_lstMarcas)?.Id ?? 0));

            btnNovoModelo.Click += (s, e) =>
            {
                var categoria = Selecionado<Categoria>(_lstCategorias);
                if (categoria == null) { Avisar("Selecione uma categoria."); return; }
                NovoItem("Novo modelo", nome => _service.CriarModelo(categoria.Id, nome), () => CarregarModelos(categoria.Id));
            };
            btnRenomearModelo.Click += (s, e) => RenomearItem(_lstModelos, "modelo", (id, nome) => _service.RenomearModelo(id, nome),
                () => CarregarModelos(Selecionado<Categoria>(_lstCategorias)?.Id ?? 0));
            btnExcluirModelo.Click += (s, e) => ExcluirItem(_lstModelos, "modelo", id => _service.ExcluirModelo(id),
                () => CarregarModelos(Selecionado<Categoria>(_lstCategorias)?.Id ?? 0));

            _lstMarcas.SelectedIndexChanged += (s, e) =>
            {
                _lstModelos.DataSource = null;
                var marca = Selecionado<Marca>(_lstMarcas);
                if (marca != null) CarregarCategorias(marca.Id);
                else _lstCategorias.DataSource = null;
            };
            _lstCategorias.SelectedIndexChanged += (s, e) =>
            {
                var categoria = Selecionado<Categoria>(_lstCategorias);
                if (categoria != null) CarregarModelos(categoria.Id);
                else _lstModelos.DataSource = null;
            };

            CarregarMarcas();
        }

        private Panel CriarColuna(string titulo, out ListBox lista, out BotaoAcao botaoNovo,
            out BotaoAcao botaoRenomear, out BotaoAcao botaoExcluir, int ordem)
        {
            var painel = new Panel
            {
                Location = new Point(16 + ordem * 258, 16),
                Size = new Size(240, 500),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left
            };
            painel.Controls.Add(new Label { Text = titulo, Font = Theme.FonteSubtitulo, AutoSize = true, Location = new Point(0, 0) });

            var listaLocal = new ListBox
            {
                Location = new Point(0, 30),
                Size = new Size(230, 280),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                DisplayMember = "Exibicao"
            };
            painel.Controls.Add(listaLocal);
            lista = listaLocal;

            // Altura generosa (3 botões empilhados de ~36px + espaçamento) para nenhum
            // botão ficar cortado embaixo, mesmo com fontes/DPI um pouco maiores.
            var linhaBotoes = new FlowLayoutPanel
            {
                Location = new Point(0, 318),
                Size = new Size(230, 172),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true
            };
            painel.Controls.Add(linhaBotoes);

            botaoNovo = new BotaoAcao { Text = "+ Novo", Margin = new Padding(0, 0, 0, 6) };
            botaoRenomear = new BotaoAcao(primario: false) { Text = "Corrigir nome", Margin = new Padding(0, 0, 0, 6) };
            botaoExcluir = new BotaoAcao(primario: false) { Text = "Excluir", ForeColor = Theme.Vermelho, Margin = new Padding(0, 0, 0, 6) };
            linhaBotoes.Controls.Add(botaoNovo);
            linhaBotoes.Controls.Add(botaoRenomear);
            linhaBotoes.Controls.Add(botaoExcluir);

            return painel;
        }

        private void CarregarMarcas()
        {
            _lstMarcas.DisplayMember = nameof(ItemExibivel.Texto);
            _lstMarcas.DataSource = _service.ListarMarcas()
                .Select(m => new ItemExibivel { Texto = $"{m.Codigo} — {m.Nome}", Objeto = m })
                .ToList();
        }

        private void CarregarCategorias(int marcaId)
        {
            _lstCategorias.DisplayMember = nameof(ItemExibivel.Texto);
            _lstCategorias.DataSource = marcaId <= 0
                ? null
                : _service.ListarCategorias(marcaId).Select(c => new ItemExibivel { Texto = $"{c.Codigo} — {c.Nome}", Objeto = c }).ToList();
            _lstModelos.DataSource = null;
        }

        private void CarregarModelos(int categoriaId)
        {
            _lstModelos.DisplayMember = nameof(ItemExibivel.Texto);
            _lstModelos.DataSource = categoriaId <= 0
                ? null
                : _service.ListarModelos(categoriaId).Select(m => new ItemExibivel { Texto = $"{m.Codigo} — {m.Nome}", Objeto = m }).ToList();
        }

        private void NovoItem(string titulo, Action<string> criar, Action recarregar)
        {
            var nome = PromptTexto(titulo, "");
            if (string.IsNullOrWhiteSpace(nome)) return;
            try
            {
                criar(nome.Trim());
                recarregar();
            }
            catch (Exception ex)
            {
                Avisar(ex.Message);
            }
        }

        private void RenomearItem(ListBox lista, string rotulo, Action<int, string> renomear, Action recarregar)
        {
            var item = lista.SelectedItem as ItemExibivel;
            if (item == null) { Avisar($"Selecione uma {rotulo} para corrigir o nome."); return; }

            var nomeAtual = NomeDe(item.Objeto);
            var novoNome = PromptTexto($"Corrigir nome da {rotulo}", nomeAtual);
            if (string.IsNullOrWhiteSpace(novoNome) || novoNome.Trim() == nomeAtual) return;

            try
            {
                renomear(IdDe(item.Objeto), novoNome.Trim());
                recarregar();
            }
            catch (Exception ex)
            {
                Avisar(ex.Message);
            }
        }

        private void ExcluirItem(ListBox lista, string rotulo, Action<int> excluir, Action recarregar)
        {
            var item = lista.SelectedItem as ItemExibivel;
            if (item == null) { Avisar($"Selecione uma {rotulo} para excluir."); return; }

            var confirmar = MessageBox.Show($"Excluir a {rotulo} \"{NomeDe(item.Objeto)}\"? Essa ação não pode ser desfeita.",
                "AG3 — Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirmar != DialogResult.Yes) return;

            try
            {
                excluir(IdDe(item.Objeto));
                recarregar();
            }
            catch (Exception ex)
            {
                Avisar(ex.Message);
            }
        }

        private static string NomeDe(object objeto)
        {
            switch (objeto)
            {
                case Marca m: return m.Nome;
                case Categoria c: return c.Nome;
                case Modelo mo: return mo.Nome;
                default: return "";
            }
        }

        private static int IdDe(object objeto)
        {
            switch (objeto)
            {
                case Marca m: return m.Id;
                case Categoria c: return c.Id;
                case Modelo mo: return mo.Id;
                default: return 0;
            }
        }

        private string PromptTexto(string titulo, string valorInicial)
        {
            using (var dialogo = new Form
            {
                Text = titulo,
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(360, 150),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            })
            {
                var txt = new TextBox { Location = new Point(16, 20), Width = 310, Text = valorInicial };
                var ok = new BotaoAcao { Text = "Confirmar", Location = new Point(16, 60), DialogResult = DialogResult.OK };
                dialogo.Controls.Add(txt);
                dialogo.Controls.Add(ok);
                dialogo.AcceptButton = ok;
                return dialogo.ShowDialog() == DialogResult.OK ? txt.Text : null;
            }
        }

        private static T Selecionado<T>(ListBox lista) where T : class =>
            (lista.SelectedItem as ItemExibivel)?.Objeto as T;

        private void Avisar(string mensagem) =>
            MessageBox.Show(mensagem, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        private class ItemExibivel
        {
            public string Texto { get; set; }
            public object Objeto { get; set; }
            public override string ToString() => Texto;
        }
    }
}
