using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using AG3.App;
using AG3.App.Forms;
using AG3.Core.Models;
using AG3.Data;
using AG3.Data.Services;
using AG3.Reports;

namespace AG3.UiTests
{
    /// <summary>
    /// Testes de interface do AG3: abre o programa de verdade, clica nos botões e confere
    /// o banco. Um "robô" responde às caixas de mensagem (MessageBox) automaticamente.
    /// </summary>
    internal static class Program
    {
        private static readonly List<(string Nome, bool Ok, string Detalhe)> Resultados = new List<(string, bool, string)>();
        private static string PastaSaida;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var pasta = Path.Combine(Path.GetTempPath(), "AG3_UiTests_" + DateTime.Now.ToString("HHmmss"));
            PastaSaida = args.Length > 0 ? args[0] : Path.Combine(pasta, "capturas");
            Directory.CreateDirectory(PastaSaida);
            Database.ConfigurarPastas(Path.Combine(pasta, "database"), Path.Combine(pasta, "backups"));
            Database.Inicializar();
            Robo.Ligar();

            Rodar("E2E: Nova Venda com crédito 3x baixa estoque e grava parcelas", E2E_NovaVendaCreditoParcelado);
            Rodar("E2E: Venda em dinheiro com troco grava o valor líquido", E2E_TrocoEmDinheiro);
            Rodar("E2E: Pix não aceita valor acima do total", E2E_PixNaoPassaDoTotal);
            Rodar("E2E: Venda sem cadastro não mexe no estoque", E2E_VendaSemCadastro);
            Rodar("E2E: Venda em andamento não se perde ao trocar de tela", E2E_VendaNaoSePerdeAoNavegar);
            Rodar("E2E: Corrigir venda (nome, preço e pagamento) pela tela", E2E_CorrigirVenda);
            Rodar("E2E: Correção bloqueada com caixa fechado", E2E_CorrecaoBloqueadaCaixaFechado);
            Rodar("E2E: Cadastro cria marca/categoria/modelo pelo botão + Nova", E2E_CadastroComCriacaoRapida);
            Rodar("Recibo PDF mostra crédito parcelado e item sem código", Recibo_MostraParcelasESemCodigo);
            Rodar("Ícones da barra lateral são desenhados (sem depender de fonte)", Icones_SaoDesenhados);
            Rodar("Layout: todas as telas x tamanhos de janela x zoom", Layout_Matriz);
            Rodar("Layout: redimensionar, maximizar, restaurar e zoom em sequência", Layout_SequenciaRedimensionamento);
            Rodar("Zoom também vale para janelas de diálogo", Zoom_ValeParaJanelasDeDialogo);

            Console.WriteLine();
            Console.WriteLine("================ RESULTADO DOS TESTES DE INTERFACE ================");
            foreach (var r in Resultados)
                Console.WriteLine($"[{(r.Ok ? "APROVADO" : "REPROVADO")}] {r.Nome}{(string.IsNullOrEmpty(r.Detalhe) ? "" : "\n           " + r.Detalhe.Replace("\n", "\n           "))}");
            Console.WriteLine($"Total: {Resultados.Count(r => r.Ok)} aprovados, {Resultados.Count(r => !r.Ok)} reprovados.");
            Console.WriteLine($"Capturas de tela em: {PastaSaida}");
            Robo.Desligar();
            return Resultados.All(r => r.Ok) ? 0 : 1;
        }

        private static void Rodar(string nome, Func<string> teste)
        {
            Robo.Mensagens.Clear();
            Robo.ResponderSim = _ => false;
            try
            {
                var erro = teste();
                Resultados.Add((nome, erro == null, erro));
            }
            catch (Exception ex)
            {
                Resultados.Add((nome, false, "Exceção: " + ex));
            }
            foreach (Form f in Application.OpenForms.Cast<Form>().ToList()) { try { f.Close(); f.Dispose(); } catch { } }
            Bombear();
        }

        // ------------------------------------------------------------------ helpers

        private static void Bombear(int vezes = 6)
        {
            for (int i = 0; i < vezes; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
        }

        private static T Campo<T>(object obj, string nome) =>
            (T)obj.GetType().GetField(nome, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(obj);

        private static object Chamar(object obj, string metodo, params object[] args) =>
            obj.GetType().GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).Invoke(obj, args);

        private static IEnumerable<Control> Todos(Control raiz)
        {
            foreach (Control c in raiz.Controls)
            {
                yield return c;
                foreach (var d in Todos(c)) yield return d;
            }
        }

        private static Button Botao(Control raiz, string textoComeca) =>
            Todos(raiz).OfType<Button>().FirstOrDefault(b => b.Visible && b.Text.StartsWith(textoComeca, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Botão \"{textoComeca}\" não encontrado na tela.");

        private static MainForm AbrirApp(Size? tamanho = null)
        {
            var f = new MainForm();
            if (tamanho.HasValue) f.Size = tamanho.Value;
            f.Show();
            Bombear();
            return f;
        }

        private static Produto CriarProduto(string tamanho, decimal preco, int estoque, decimal custo = 40m)
        {
            var e = new EstoqueService();
            var marca = e.ListarMarcas().FirstOrDefault(m => m.Nome == "Profeta") ?? e.CriarMarca("Profeta");
            var cat = e.ListarCategorias(marca.Id).FirstOrDefault() ?? e.CriarCategoria(marca.Id, "Camisas");
            var mod = e.ListarModelos(cat.Id).FirstOrDefault() ?? e.CriarModelo(cat.Id, "Texturizada");
            return e.CadastrarProduto(new Produto { ModeloId = mod.Id, Tamanho = tamanho, Nome = "Camisa Texturizada " + tamanho, PrecoVenda = preco, PrecoCusto = custo, QuantidadeEstoque = estoque });
        }

        private static Venda UltimaVenda() => new VendaService().ListarPorPeriodo(DateTime.Today, DateTime.Today.AddDays(1)).OrderByDescending(v => v.NumeroVenda).FirstOrDefault();

        private static void AdicionarProdutoNaTela(Control venda, string codigo, int qtd)
        {
            Campo<TextBox>(venda, "_txtBusca").Text = codigo;
            Chamar(venda, "Buscar");
            Campo<NumericUpDown>(venda, "_numQuantidadeAdicionar").Value = qtd;
            Botao(venda, "Adicionar produto").PerformClick();
            Bombear();
        }

        private static void Pagar(Control painelPai, string forma, decimal? valor = null, int parcelas = 1)
        {
            var painel = Todos(painelPai).First(c => c.GetType().Name == "PainelPagamento");
            Botao(painel, forma).PerformClick();
            if (parcelas > 1) Campo<ComboBox>(painel, "_cmbParcelas").SelectedIndex = parcelas - 1;
            if (valor.HasValue) Campo<NumericUpDown>(painel, "_numValor").Value = valor.Value;
            Botao(painel, "Adicionar pagamento").PerformClick();
            Bombear();
        }

        private static void Capturar(Form f, string nome)
        {
            f.Refresh(); Bombear(2);
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.Combine(PastaSaida, nome + ".png"));
            }
        }

        // ------------------------------------------------------------------ E2E

        private static string E2E_NovaVendaCreditoParcelado()
        {
            var p = CriarProduto("P", 100m, 5);
            var f = AbrirApp();
            f.Navegar("NovaVenda");
            var tela = f.TelaAtual;
            AdicionarProdutoNaTela(tela, p.Codigo, 2);
            Pagar(tela, "Crédito", parcelas: 3);           // valor já vem sugerido (200)
            Capturar(f, "e2e_nova_venda_antes_de_finalizar");
            Botao(tela, "FINALIZAR VENDA").PerformClick();
            Bombear();

            var v = UltimaVenda();
            if (v == null) return "Nenhuma venda foi gravada. Mensagens: " + string.Join(" | ", Robo.Mensagens);
            if (v.ValorTotal != 200m) return $"Total gravado {v.ValorTotal}, esperado 200.";
            var pg = v.Pagamentos.Single();
            if (pg.FormaPagamento != FormaPagamento.CartaoCredito || pg.Parcelas != 3) return $"Pagamento gravado errado: {pg.DescricaoCompleta}";
            var estoque = new EstoqueService().ObterPorId(p.Id).QuantidadeEstoque;
            if (estoque != 3) return $"Estoque ficou {estoque}, esperado 3.";
            if (!Robo.Mensagens.Any(m => m.Contains("EMITIR RECIBO"))) return "A pergunta 'EMITIR RECIBO DO CLIENTE?' não apareceu.";
            if (Campo<System.Collections.IList>(tela, "_itens").Count != 0) return "A tela não foi limpa após finalizar.";
            return null;
        }

        private static string E2E_TrocoEmDinheiro()
        {
            var p = CriarProduto("M", 80m, 5);
            var f = AbrirApp();
            f.Navegar("NovaVenda");
            var tela = f.TelaAtual;
            AdicionarProdutoNaTela(tela, p.Codigo, 1);
            Pagar(tela, "Dinheiro", 100m);
            Botao(tela, "FINALIZAR VENDA").PerformClick();
            Bombear();

            var v = UltimaVenda();
            if (v?.ValorTotal != 80m) return "Venda de R$ 80 não foi gravada.";
            if (v.Pagamentos.Single().Valor != 80m) return $"Dinheiro gravado {v.Pagamentos.Single().Valor}, esperado 80 (líquido, sem o troco).";
            if (!Robo.Mensagens.Any(m => m.Contains("TROCO: R$ 20,00"))) return "Mensagem de troco R$ 20,00 não apareceu. Mensagens: " + string.Join(" | ", Robo.Mensagens);
            return null;
        }

        private static string E2E_PixNaoPassaDoTotal()
        {
            var p = CriarProduto("G", 50m, 5);
            var f = AbrirApp();
            f.Navegar("NovaVenda");
            var tela = f.TelaAtual;
            AdicionarProdutoNaTela(tela, p.Codigo, 1);
            int antes = new VendaService().ListarDoDia(DateTime.Today).Count;
            Pagar(tela, "Pix", 70m);
            if (!Robo.Mensagens.Any(m => m.Contains("Troco só existe em dinheiro"))) return "Deveria avisar que Pix não pode passar do total.";
            var painel = Todos(tela).First(c => c.GetType().Name == "PainelPagamento");
            var lista = (System.Collections.IList)painel.GetType().GetProperty("Pagamentos").GetValue(painel);
            if (lista.Count != 0) return "O pagamento inválido foi aceito.";
            if (new VendaService().ListarDoDia(DateTime.Today).Count != antes) return "Gravou venda indevida.";
            return null;
        }

        private static string E2E_VendaSemCadastro()
        {
            var p = CriarProduto("GG", 90m, 7);
            var f = AbrirApp();
            f.Navegar("VendaAvulsa");
            var tela = f.TelaAtual;
            Campo<TextBox>(tela, "_txtDescricao").Text = "Cinto de couro";
            Campo<NumericUpDown>(tela, "_numQtd").Value = 2;
            Campo<NumericUpDown>(tela, "_numPreco").Value = 45m;
            Botao(tela, "Adicionar item").PerformClick();
            Bombear();
            Pagar(tela, "Débito");
            Capturar(f, "e2e_venda_sem_cadastro");
            Botao(tela, "FINALIZAR VENDA").PerformClick();
            Bombear();

            var v = UltimaVenda();
            if (v?.ValorTotal != 90m) return "Venda sem cadastro não gravada corretamente.";
            if (v.Itens.Single().ProdutoId != null) return "Item sem cadastro ficou ligado a um produto.";
            if (new EstoqueService().ObterPorId(p.Id).QuantidadeEstoque != 7) return "Estoque foi alterado indevidamente.";
            return null;
        }

        private static string E2E_VendaNaoSePerdeAoNavegar()
        {
            var p = CriarProduto("XG", 60m, 5);
            var f = AbrirApp();
            f.Navegar("NovaVenda");
            var tela = f.TelaAtual;
            AdicionarProdutoNaTela(tela, p.Codigo, 1);
            f.Navegar("Estoque");
            f.Navegar("NovaVenda");
            var itens = Campo<System.Collections.IList>(f.TelaAtual, "_itens");
            if (itens.Count != 1) return "A venda em andamento foi perdida ao trocar de tela.";
            Chamar(f.TelaAtual, "LimparVenda");
            return null;
        }

        private static string E2E_CorrigirVenda()
        {
            var p = CriarProduto("PP", 120m, 4);
            var venda = new VendaService().FinalizarVenda(new Venda
            {
                Itens = { new VendaItem { ProdutoId = p.Id, CodigoProduto = p.Codigo, NomeProduto = p.Nome, Quantidade = 1, PrecoUnitario = 120m, PrecoCustoUnitario = 40m } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 120m } }
            });

            var form = new EditarVendaForm(new VendaService().ObterVenda(venda.Id));
            form.Show();
            Bombear();
            var grid = Campo<DataGridView>(form, "_grid");
            grid.Rows[0].Cells["Nome"].Value = "Camisa Texturizada PP (corrigida)";
            Chamar(form, "Grid_CellEndEdit", grid, new DataGridViewCellEventArgs(grid.Columns["Nome"].Index, 0));
            Bombear();
            grid.Rows[0].Cells["Preco"].Value = "99,90";
            Chamar(form, "Grid_CellEndEdit", grid, new DataGridViewCellEventArgs(grid.Columns["Preco"].Index, 0));
            Bombear();

            // Troca o pagamento: remove o dinheiro e paga o novo total no crédito 2x.
            var painel = Todos(form).First(c => c.GetType().Name == "PainelPagamento");
            var gridPg = Campo<DataGridView>(painel, "_grid");
            var evRemover = typeof(DataGridView).GetMethod("OnCellContentClick", BindingFlags.NonPublic | BindingFlags.Instance);
            evRemover.Invoke(gridPg, new object[] { new DataGridViewCellEventArgs(gridPg.Columns["Remover"].Index, 0) });
            Bombear();
            Pagar(form, "Crédito", parcelas: 2);
            Capturar(form, "e2e_corrigir_venda");

            Robo.ResponderSim = msg => msg.Contains("Confirmar a correção");
            Botao(form, "SALVAR CORREÇÃO").PerformClick();
            Bombear();

            var e = new VendaService().ObterVenda(venda.Id);
            if (e.Itens.Single().NomeProduto != "Camisa Texturizada PP (corrigida)") return "Nome não foi corrigido. Mensagens: " + string.Join(" | ", Robo.Mensagens);
            if (e.Itens.Single().PrecoUnitario != 99.90m) return $"Preço ficou {e.Itens.Single().PrecoUnitario}, esperado 99,90.";
            if (e.ValorTotal != 99.90m) return "Total não recalculado.";
            if (e.Pagamentos.Count != 1 || e.Pagamentos[0].Parcelas != 2) return "Pagamento não corrigido para crédito 2x.";
            if (new VendaService().ListarEdicoes(venda.Id).Count != 1) return "Auditoria da correção não registrada.";
            if (new EstoqueService().ObterPorId(p.Id).QuantidadeEstoque != 3) return "Correção alterou o estoque indevidamente.";
            return null;
        }

        private static string E2E_CorrecaoBloqueadaCaixaFechado()
        {
            var caixa = new CaixaService();
            if (!caixa.CaixaJaFechado(DateTime.Today)) caixa.FecharCaixa(DateTime.Today);
            try
            {
                var f = AbrirApp();
                f.Navegar("Historico");
                var tela = f.TelaAtual;
                var grid = Todos(tela).OfType<DataGridView>().First();
                if (grid.Rows.Count == 0) return "Histórico vazio — deveria listar as vendas de hoje.";
                grid.Rows[0].Selected = true;
                int abertos = Application.OpenForms.Count;
                Botao(tela, "Corrigir venda").PerformClick();
                Bombear();
                if (!Robo.Mensagens.Any(m => m.Contains("já foi fechado"))) return "Não avisou que o caixa está fechado.";
                if (Application.OpenForms.OfType<EditarVendaForm>().Any()) return "Abriu a correção mesmo com caixa fechado.";
                return null;
            }
            finally
            {
                caixa.ReabrirCaixa(DateTime.Today);
            }
        }

        private static string E2E_CadastroComCriacaoRapida()
        {
            var form = new ProdutoCadastroForm(null);
            form.Show();
            Bombear();
            var respostas = new Queue<string>(new[] { "Marca Rápida", "Bermudas", "Cargo" });
            // O diálogo de texto é um Form modal nosso: preenche e confirma pelo robô.
            Robo.PreencherTexto = () => respostas.Count > 0 ? respostas.Dequeue() : null;
            Botao(form, "+ Nova").PerformClick(); Bombear();
            var botoesNovo = Todos(form).OfType<Button>().Where(b => b.Text == "+ Nova").ToList();
            botoesNovo[1].PerformClick(); Bombear();
            botoesNovo[2].PerformClick(); Bombear();
            Robo.PreencherTexto = null;

            var cmbModelo = Campo<ComboBox>(form, "_cmbModelo");
            if (!(cmbModelo.SelectedItem is Modelo m) || m.Nome != "Cargo") return "O modelo criado pelo botão + Nova não ficou selecionado.";
            Campo<TextBox>(form, "_txtTamanho").Text = "42";
            Campo<TextBox>(form, "_txtNome").Text = "Bermuda Cargo 42";
            Campo<NumericUpDown>(form, "_numVenda").Value = 150m;
            Campo<NumericUpDown>(form, "_numEstoque").Value = 3m;
            Botao(form, "Salvar").PerformClick();
            Bombear();
            var salvo = new EstoqueService().Listar(termoBusca: "Bermuda Cargo 42").SingleOrDefault();
            if (salvo == null) return "Produto não foi salvo. Mensagens: " + string.Join(" | ", Robo.Mensagens);
            if (salvo.MarcaNome != "Marca Rápida" || salvo.CategoriaNome != "Bermudas") return "Produto ligado à hierarquia errada.";
            return null;
        }

        // ------------------------------------------------------------------ recibo / ícones

        private static string Recibo_MostraParcelasESemCodigo()
        {
            var venda = new VendaService().FinalizarVenda(new Venda
            {
                Itens = { new VendaItem { ProdutoId = null, CodigoProduto = "", NomeProduto = "Meia avulsa", Quantidade = 1, PrecoUnitario = 300m, PrecoCustoUnitario = 0 } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 300m, Parcelas = 6 } }
            });
            var doc = new ReciboPdfService().Gerar(new VendaService().ObterVenda(venda.Id), new LojaConfig { NomeLoja = "AG3" });
            doc.Options.CompressContentStreams = false;
            using (var ms = new MemoryStream())
            {
                doc.Save(ms);
                var texto = Encoding.GetEncoding(1252).GetString(ms.ToArray());
                if (!texto.Contains("%PDF")) return "Arquivo gerado não é PDF.";
                if (!texto.Contains("6x")) return "Recibo não mostra '6x' (crédito parcelado).";
                if (!texto.Contains("s/ c")) return "Recibo não mostra 's/ cód.' para item sem código.";
            }
            return null;
        }

        private static string Icones_SaoDesenhados()
        {
            var f = AbrirApp(new Size(1320, 780));
            var botoes = Todos(f).Where(c => c.GetType().Name == "SidebarButton").ToList();
            if (botoes.Count != 8) return $"Esperava 8 botões na barra lateral, achei {botoes.Count}.";
            var problemas = new List<string>();
            foreach (var b in botoes)
            {
                using (var bmp = new Bitmap(b.Width, b.Height))
                {
                    b.DrawToBitmap(bmp, new Rectangle(0, 0, b.Width, b.Height));
                    // Região do ícone: entre ~45% e ~95% da altura a partir da esquerda.
                    int x0 = (int)(b.Height * .45), x1 = (int)(b.Height * .95), claros = 0;
                    for (int x = x0; x < x1; x++)
                        for (int y = 0; y < b.Height; y++)
                        {
                            var px = bmp.GetPixel(x, y);
                            if (px.R + px.G + px.B > 300) claros++;
                        }
                    if (claros < 12) problemas.Add($"\"{b.Text}\" sem ícone visível ({claros} px)");
                    if (b.Text.Any(ch => ch > 0x2000 && ch != '—')) problemas.Add($"\"{b.Text}\" ainda tem símbolo especial no texto");
                }
            }
            Capturar(f, "barra_lateral_icones");
            return problemas.Count == 0 ? null : string.Join("; ", problemas);
        }

        // ------------------------------------------------------------------ layout

        private static readonly string[] Telas = { "Dashboard", "Estoque", "NovaVenda", "VendaAvulsa", "Historico", "Fechamento", "Relatorios", "Configuracoes" };

        private static List<string> ProblemasDeLayout(MainForm f, string contexto)
        {
            var problemas = new List<string>();
            var viewport = Campo<Panel>(f, "_viewport");
            var raiz = Campo<Panel>(f, "_raiz");
            float zoom = Campo<float>(f, "_escalaAtual");
            var minimo = (Size)typeof(MainForm).GetField("TamanhoMinimo", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            int minW = (int)Math.Ceiling(minimo.Width * zoom), minH = (int)Math.Ceiling(minimo.Height * zoom);

            // Canvas: se a janela comporta o mínimo, o canvas deve ocupar exatamente a área
            // visível (sem faixa vazia e sem rolagem). Se não comporta, fica no mínimo e rola.
            if (viewport.ClientSize.Width >= minW && raiz.Width != viewport.ClientSize.Width)
                problemas.Add($"{contexto}: canvas com largura {raiz.Width} mas área visível {viewport.ClientSize.Width} (sobra/rolagem indevida)");
            if (viewport.ClientSize.Height >= minH && raiz.Height != viewport.ClientSize.Height)
                problemas.Add($"{contexto}: canvas com altura {raiz.Height} mas área visível {viewport.ClientSize.Height}");
            if (raiz.Width < minW - 1 || raiz.Height < minH - 1)
                problemas.Add($"{contexto}: canvas {raiz.Size} menor que o mínimo {minW}x{minH} — interface espremida");

            var tela = f.TelaAtual;
            if (tela == null) { problemas.Add($"{contexto}: nenhuma tela visível"); return problemas; }

            void Visitar(Control pai)
            {
                bool paiRolaVertical = pai is ScrollableControl sc && sc.AutoScroll && !(pai is UserControl);
                foreach (Control c in pai.Controls)
                {
                    if (!c.Visible) continue;
                    string nome = $"{c.GetType().Name}\"{(c.Text.Length > 25 ? c.Text.Substring(0, 25) : c.Text)}\"";
                    // Rótulo automático sem texto tem largura 0 por natureza (ex.: "Falta pagar" vazio).
                    bool rotuloVazio = c is Label rl && rl.AutoSize && rl.Text.Length == 0;
                    if ((c.Width <= 0 || c.Height <= 0) && !rotuloVazio)
                        problemas.Add($"{contexto}: {nome} com tamanho inválido {c.Size}");
                    var area = pai.ClientSize;
                    if (c.Left < -1 || c.Right > area.Width + 1)
                        problemas.Add($"{contexto}: {nome} sai pela lateral de {pai.GetType().Name} (x {c.Left}..{c.Right}, área {area.Width})");
                    if (!paiRolaVertical && (c.Top < -1 || c.Bottom > area.Height + 1))
                        problemas.Add($"{contexto}: {nome} sai por baixo de {pai.GetType().Name} (y {c.Top}..{c.Bottom}, área {area.Height})");
                    if (c is DataGridView || c is NumericUpDown || c is ComboBox || c is DateTimePicker || c is TextBoxBase
                        || c is ListBox || c is ButtonBase || c is Label || c is PictureBox || c is CheckBox)
                        continue;
                    Visitar(c);
                }
            }
            Visitar(tela);

            // As fontes têm que acompanhar o zoom (Control.Scale sozinho NÃO escala fontes —
            // foi a causa das caixinhas que não cresciam). FonteBase do tema = 9,5pt.
            var esperado = 9.5f * zoom;
            foreach (var caixa in Todos(tela).OfType<TextBox>().Where(t => t.Visible && !t.Multiline).Take(3))
                if (Math.Abs(caixa.Font.Size - esperado) > 0.6f)
                    problemas.Add($"{contexto}: caixa de texto com fonte {caixa.Font.Size}pt, esperado ~{esperado:0.0}pt");
            foreach (var grade in Todos(tela).OfType<DataGridView>().Where(g => g.Visible).Take(2))
                if (Math.Abs(grade.DefaultCellStyle.Font.Size - esperado) > 0.6f)
                    problemas.Add($"{contexto}: tabela com fonte {grade.DefaultCellStyle.Font.Size}pt, esperado ~{esperado:0.0}pt");
            return problemas;
        }

        private static string Zoom_ValeParaJanelasDeDialogo()
        {
            var f = AbrirApp(new Size(1320, 780));
            Chamar(f, "AplicarEscala", 1.3f, false);
            var dialogo = new ProdutoCadastroForm(null) { Owner = f };
            dialogo.Show();
            Bombear();
            var problemas = new List<string>();
            var caixa = Todos(dialogo).OfType<TextBox>().First();
            if (Math.Abs(caixa.Font.Size - 9.5f * 1.3f) > 0.6f) problemas.Add($"fonte do cadastro {caixa.Font.Size}pt, esperado ~12,4pt");
            var area = Screen.FromControl(dialogo).WorkingArea;
            if (dialogo.Width > area.Width || dialogo.Height > area.Height) problemas.Add($"janela {dialogo.Size} maior que a tela {area.Size}");
            Capturar(dialogo, "dialogo_cadastro_zoom130");
            dialogo.Close();
            Chamar(f, "AplicarEscala", 1.0f, false);
            return problemas.Count == 0 ? null : string.Join("; ", problemas);
        }

        private static string Layout_Matriz()
        {
            var tamanhos = new[] { new Size(800, 560), new Size(1024, 640), new Size(1366, 728), new Size(1600, 900) };
            var zooms = new[] { 0.8f, 1.0f, 1.3f };
            var problemas = new List<string>();
            foreach (var zoom in zooms)
            {
                new AG3.Data.Repositories.ConfiguracaoRepository().SalvarValor("EscalaInterface", zoom.ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach (var tam in tamanhos)
                {
                    var f = AbrirApp(tam);
                    foreach (var t in Telas)
                    {
                        f.Navegar(t);
                        Bombear(3);
                        problemas.AddRange(ProblemasDeLayout(f, $"{t} {tam.Width}x{tam.Height} zoom {zoom * 100:0}%"));
                        if (tam.Width == 1366 && (zoom == 1.0f || zoom == 1.3f))
                            Capturar(f, $"layout_{t}_{tam.Width}x{tam.Height}_zoom{zoom * 100:0}");
                    }
                    f.Close(); f.Dispose();
                }
            }
            new AG3.Data.Repositories.ConfiguracaoRepository().SalvarValor("EscalaInterface", "1.0");
            return problemas.Count == 0 ? null : $"{problemas.Count} problema(s):\n" + string.Join("\n", problemas.Distinct().Take(40));
        }

        private static string Layout_SequenciaRedimensionamento()
        {
            var problemas = new List<string>();
            var f = AbrirApp(new Size(1320, 780));
            var passos = new List<(string, Action)>
            {
                ("abre 1320x780", () => { }),
                ("encolhe para 900x600", () => f.Size = new Size(900, 600)),
                ("aumenta para 1600x900", () => f.Size = new Size(1600, 900)),
                ("maximiza", () => f.WindowState = FormWindowState.Maximized),
                ("zoom 130% maximizado", () => Chamar(f, "AplicarEscala", 1.3f, false)),
                ("restaura", () => f.WindowState = FormWindowState.Normal),
                ("encolhe ao mínimo", () => f.Size = f.MinimumSize),
                ("zoom 80%", () => Chamar(f, "AplicarEscala", 0.8f, false)),
                ("aumenta para 1366x728", () => f.Size = new Size(1366, 728)),
                ("zoom volta a 100%", () => Chamar(f, "AplicarEscala", 1.0f, false)),
                ("maximiza de novo", () => f.WindowState = FormWindowState.Maximized),
                ("restaura de novo", () => f.WindowState = FormWindowState.Normal),
            };
            foreach (var (nome, acao) in passos)
            {
                acao();
                Bombear(4);
                foreach (var t in Telas)
                {
                    f.Navegar(t);
                    Bombear(2);
                    problemas.AddRange(ProblemasDeLayout(f, $"[{nome}] {t}"));
                }
                if (nome == "zoom 130% maximizado" || nome == "encolhe ao mínimo" || nome == "maximiza de novo")
                {
                    f.Navegar("NovaVenda"); Bombear(2);
                    Capturar(f, "sequencia_" + nome.Replace(" ", "_").Replace("%", ""));
                }
            }
            // Fonte da barra lateral não pode "voltar a 100%" ao trocar de tela com zoom.
            Chamar(f, "AplicarEscala", 1.3f, false);
            f.Navegar("Estoque"); f.Navegar("Dashboard");
            var botao = Todos(f).First(c => c.GetType().Name == "SidebarButton" && c.Text == "Estoque");
            var botaoAtivo = Todos(f).First(c => c.GetType().Name == "SidebarButton" && c.Text == "Dashboard");
            if (Math.Abs(botao.Font.Size - botaoAtivo.Font.Size) > 0.1f || botao.Font.Size < 9.5f * 1.25f)
                problemas.Add($"Fonte da barra lateral perdeu o zoom ao trocar de tela ({botao.Font.Size}pt vs {botaoAtivo.Font.Size}pt)");
            f.Close(); f.Dispose();
            return problemas.Count == 0 ? null : $"{problemas.Count} problema(s):\n" + string.Join("\n", problemas.Distinct().Take(40));
        }
    }

    /// <summary>
    /// "Robô" que responde às caixas de diálogo do Windows sozinho: lê o texto, registra e
    /// clica em Sim/Não/OK. Também preenche o diálogo de texto do AG3 (Dialogo.PedirTexto).
    /// Funciona porque o Timer do Windows Forms continua rodando dentro de janelas modais.
    /// </summary>
    internal static class Robo
    {
        public static readonly List<string> Mensagens = new List<string>();
        public static Func<string, bool> ResponderSim = _ => false;
        public static Func<string> PreencherTexto;
        private static readonly HashSet<IntPtr> Tratados = new HashSet<IntPtr>();
        private static Timer _timer;

        public static void Ligar() { _timer = new Timer { Interval = 60 }; _timer.Tick += (s, e) => Varrer(); _timer.Start(); }
        public static void Desligar() => _timer?.Stop();

        private static void Varrer()
        {
            // 1) Caixas de mensagem nativas (MessageBox) — classe "#32770".
            EnumThreadWindows(GetCurrentThreadId(), (h, l) =>
            {
                var cls = new StringBuilder(64);
                GetClassName(h, cls, 64);
                if (cls.ToString() == "#32770" && IsWindowVisible(h) && Tratados.Add(h))
                {
                    var texto = TextoDoDialogo(h);
                    Mensagens.Add(texto);
                    bool simNao = GetDlgItem(h, 6) != IntPtr.Zero;
                    int id = simNao ? (ResponderSim(texto) ? 6 : 7) : (GetDlgItem(h, 1) != IntPtr.Zero ? 1 : 2);
                    PostMessage(h, 0x0111, (IntPtr)id, IntPtr.Zero);
                }
                return true;
            }, IntPtr.Zero);

            // 2) Diálogo de texto do AG3 (um Form nosso com TextBox + "Confirmar").
            if (PreencherTexto != null)
            {
                foreach (Form f in Application.OpenForms.Cast<Form>().ToList())
                {
                    if (!f.Modal || f.Tag as string == "robo") continue;
                    var txt = Todos(f).OfType<TextBox>().FirstOrDefault();
                    var ok = Todos(f).OfType<Button>().FirstOrDefault(b => b.Text == "Confirmar");
                    if (txt == null || ok == null) continue;
                    f.Tag = "robo";
                    txt.Text = PreencherTexto() ?? "";
                    ok.PerformClick();
                }
            }
        }

        private static IEnumerable<Control> Todos(Control raiz)
        {
            foreach (Control c in raiz.Controls) { yield return c; foreach (var d in Todos(c)) yield return d; }
        }

        private static string TextoDoDialogo(IntPtr h)
        {
            var sb = new StringBuilder();
            EnumChildWindows(h, (c, l) =>
            {
                var cls = new StringBuilder(32); GetClassName(c, cls, 32);
                if (cls.ToString() == "Static")
                {
                    var t = new StringBuilder(2048); GetWindowText(c, t, 2048);
                    sb.Append(t).Append(' ');
                }
                return true;
            }, IntPtr.Zero);
            return sb.ToString().Trim();
        }

        private delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint tid, EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr h, EnumProc cb, IntPtr l);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr h, int id);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    }
}
