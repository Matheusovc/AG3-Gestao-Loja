using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using AG3.App.Forms;
using AG3.App.UI;
using AG3.Data.Repositories;

namespace AG3.App
{
    public class MainForm : Form
    {
        public const string Versao = "1.1.0";

        private readonly Panel _sidebar = new Panel();
        private readonly Panel _conteudo = new Panel();
        // _viewport: área com rolagem que ocupa a janela.
        // _raiz: "canvas" com TODA a aplicação (barra lateral + conteúdo).
        //  - Acompanha o tamanho da janela (responsivo: maximizar/restaurar/arrastar a borda).
        //  - Nunca fica menor que TamanhoMinimo x zoom; abaixo disso aparece rolagem em vez
        //    de espremer e embaralhar os controles.
        //  - O zoom escala o canvas inteiro de uma vez (fontes, campos, botões, tabelas).
        private readonly Panel _viewport = new PainelSemSaltoDeRolagem();
        private readonly Panel _raiz = new Panel();
        private readonly Dictionary<string, SidebarButton> _botoes = new Dictionary<string, SidebarButton>();
        private readonly Dictionary<string, Control> _telas = new Dictionary<string, Control>();
        private readonly Dictionary<string, Func<Control>> _fabricas = new Dictionary<string, Func<Control>>();
        private string _telaAtual;

        private readonly ConfiguracaoRepository _config = new ConfiguracaoRepository();
        private const float EscalaMin = 0.7f, EscalaMax = 1.6f, EscalaPasso = 0.1f;
        private const int LarguraSidebar = 230, PaddingConteudo = 24;
        // Menor tamanho em que a aplicação cabe sem espremer (a 100%): barra lateral + tela
        // de projeto (TelaBase.TamanhoProjeto) + margens.
        private static readonly Size TamanhoMinimo = new Size(
            LarguraSidebar + TelaBase.TamanhoProjeto.Width + 2 * PaddingConteudo,
            TelaBase.TamanhoProjeto.Height + 2 * PaddingConteudo);
        private float _escalaAtual = 1.0f;
        private bool _ajustandoCanvas;
        private Label _lblZoom;

        public static string CaminhoLogo { get; private set; }

        public MainForm()
        {
            Text = $"AG3 — Gestão da Loja  (versão {Versao})";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(760, 520);
            Size = new Size(1320, 780);
            BackColor = Theme.FundoConteudo;
            Font = Theme.FonteBase;
            Icon = CarregarIcone();
            KeyPreview = true; // permite atalhos de zoom em qualquer tela

            ResolverCaminhoLogo();
            MontarSidebar();

            _conteudo.Dock = DockStyle.Fill;
            _conteudo.BackColor = Theme.FundoConteudo;
            _conteudo.Padding = new Padding(PaddingConteudo);

            _raiz.Size = TamanhoMinimo;
            _raiz.BackColor = Theme.FundoConteudo;
            _raiz.Controls.Add(_conteudo);
            _raiz.Controls.Add(_sidebar);

            _viewport.Dock = DockStyle.Fill;
            _viewport.AutoScroll = true;
            _viewport.BackColor = Theme.FundoConteudo;
            _viewport.Controls.Add(_raiz);
            _viewport.Resize += (s, e) => AjustarCanvas();
            Controls.Add(_viewport);

            RegistrarTela("Dashboard", () => new DashboardView());
            RegistrarTela("Estoque", () => new EstoqueView());
            RegistrarTela("NovaVenda", () => new VendaView());
            RegistrarTela("VendaAvulsa", () => new VendaAvulsaView());
            RegistrarTela("Historico", () => new HistoricoVendasView());
            RegistrarTela("Fechamento", () => new FechamentoCaixaView());
            RegistrarTela("Relatorios", () => new RelatoriosView());
            RegistrarTela("Configuracoes", () => new ConfiguracoesView());

            Navegar("Dashboard");
        }

        private static void ResolverCaminhoLogo()
        {
            var caminho = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "logo_ag3.png");
            CaminhoLogo = File.Exists(caminho) ? caminho : null;
        }

        private Icon CarregarIcone()
        {
            try
            {
                var caminhoIco = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "app.ico");
                return File.Exists(caminhoIco) ? new Icon(caminhoIco) : SystemIcons.Application;
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        private void MontarSidebar()
        {
            _sidebar.Dock = DockStyle.Left;
            _sidebar.Width = LarguraSidebar;
            _sidebar.BackColor = Theme.Preto;

            var painelTopo = new Panel { Dock = DockStyle.Top, Height = 90, BackColor = Theme.Preto };
            Image logo = null;
            if (CaminhoLogo != null)
            {
                // Carrega para a memória (não deixa o arquivo travado) e tolera arquivo corrompido.
                try { using (var img = Image.FromFile(CaminhoLogo)) logo = new Bitmap(img); } catch { logo = null; }
            }
            if (logo != null)
            {
                painelTopo.Controls.Add(new PictureBox { Image = logo, SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, Padding = new Padding(16) });
            }
            else
            {
                painelTopo.Controls.Add(new Label
                {
                    Text = "AG3",
                    Dock = DockStyle.Fill,
                    ForeColor = Theme.Amarelo,
                    Font = new Font("Segoe UI", 26f, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleCenter
                });
            }
            _sidebar.Controls.Add(painelTopo);
            _sidebar.Controls.Add(MontarPainelZoom());

            // Botões adicionados em ordem inversa por causa do Dock = Top (empilha de cima para baixo).
            AdicionarBotao("Configuracoes", "Configurações", Icone.Engrenagem);
            AdicionarBotao("Relatorios", "Relatórios", Icone.Relatorio);
            AdicionarBotao("Fechamento", "Fechamento de Caixa", Icone.Dinheiro);
            AdicionarBotao("Historico", "Histórico de Vendas", Icone.Recibo);
            AdicionarBotao("VendaAvulsa", "Venda sem Cadastro", Icone.Etiqueta);
            AdicionarBotao("NovaVenda", "Nova Venda", Icone.Carrinho);
            AdicionarBotao("Estoque", "Estoque", Icone.Caixa);
            AdicionarBotao("Dashboard", "Dashboard", Icone.Casa);

            _sidebar.Controls.SetChildIndex(painelTopo, _sidebar.Controls.Count - 1);
        }

        private Panel MontarPainelZoom()
        {
            var painel = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Theme.PretoClaro, Padding = new Padding(10, 8, 10, 8) };
            painel.Controls.Add(new Label { Text = "Tamanho da tela", Dock = DockStyle.Top, ForeColor = Theme.TextoSecundario, Font = Theme.FonteBase, Height = 20 });

            var linha = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.PretoClaro };
            linha.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
            linha.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            linha.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));

            var btnMenos = new BotaoZoom { Text = "A−" };
            btnMenos.Click += (s, e) => AplicarEscala(_escalaAtual - EscalaPasso);
            linha.Controls.Add(btnMenos, 0, 0);

            _lblZoom = new Label { Text = "100%", Dock = DockStyle.Fill, ForeColor = Theme.Amarelo, Font = Theme.FonteNegrito, TextAlign = ContentAlignment.MiddleCenter };
            linha.Controls.Add(_lblZoom, 1, 0);

            var btnMais = new BotaoZoom { Text = "A+" };
            btnMais.Click += (s, e) => AplicarEscala(_escalaAtual + EscalaPasso);
            linha.Controls.Add(btnMais, 2, 0);

            painel.Controls.Add(linha);
            linha.BringToFront();
            return painel;
        }

        /// <summary>
        /// Painel com rolagem que NÃO "pula" sozinho quando um campo recebe foco (comportamento
        /// padrão do Windows Forms). Sem isso, com zoom alto numa janela pequena, clicar num
        /// campo arrastava a tela e a barra lateral sumia de vista.
        /// </summary>
        private class PainelSemSaltoDeRolagem : Panel
        {
            protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;
        }

        private class BotaoZoom : Button
        {
            public BotaoZoom()
            {
                Dock = DockStyle.Fill;
                FlatStyle = FlatStyle.Flat;
                BackColor = Theme.Amarelo;
                ForeColor = Theme.Preto;
                Font = Theme.FonteNegrito;
                Cursor = Cursors.Hand;
                Margin = new Padding(2, 0, 2, 0);
                TabStop = false;
                FlatAppearance.BorderSize = 0;
                FlatAppearance.MouseOverBackColor = Theme.AmareloEscuro;
            }
            protected override bool ShowFocusCues => false;
        }

        /// <summary>
        /// Dimensiona o canvas: ocupa toda a área visível da janela, mas nunca fica menor que
        /// o mínimo (x zoom). Se o mínimo não couber, o canvas fica no mínimo e a área externa
        /// mostra barras de rolagem — a interface nunca é espremida até quebrar.
        /// </summary>
        private void AjustarCanvas()
        {
            if (_ajustandoCanvas) return;
            _ajustandoCanvas = true;
            try
            {
                int minW = (int)Math.Ceiling(TamanhoMinimo.Width * _escalaAtual);
                int minH = (int)Math.Ceiling(TamanhoMinimo.Height * _escalaAtual);
                int w = _viewport.Width, h = _viewport.Height; // tamanho externo (sem barras)
                if (w <= 0 || h <= 0) return;

                bool rolaHorizontal = minW > w;
                if (rolaHorizontal) h -= SystemInformation.HorizontalScrollBarHeight;
                bool rolaVertical = minH > h;
                if (rolaVertical)
                {
                    w -= SystemInformation.VerticalScrollBarWidth;
                    if (!rolaHorizontal && minW > w) { rolaHorizontal = true; h -= SystemInformation.HorizontalScrollBarHeight; }
                }

                _viewport.SuspendLayout();
                if (!rolaHorizontal && !rolaVertical)
                {
                    // Cabe tudo: desliga a rolagem ANTES de dimensionar. Se as barras já
                    // estivessem visíveis (ex.: logo após um zoom), um canvas do tamanho
                    // externo "não caberia" na área interna e elas nunca sumiriam.
                    if (_viewport.AutoScroll)
                    {
                        _viewport.AutoScrollPosition = Point.Empty;
                        _viewport.AutoScroll = false;
                    }
                    _raiz.Location = Point.Empty;
                    _raiz.Size = _viewport.ClientSize;
                }
                else
                {
                    if (!_viewport.AutoScroll) _viewport.AutoScroll = true;
                    var alvo = new Size(Math.Max(minW, w), Math.Max(minH, h));
                    if (_raiz.Size != alvo) _raiz.Size = alvo;
                }
                _viewport.ResumeLayout(true);
            }
            finally
            {
                _ajustandoCanvas = false;
            }
        }

        /// <summary>
        /// Zoom estilo navegador: escala o canvas inteiro da aplicação (barra lateral +
        /// conteúdo) de uma vez com Control.Scale. A JANELA não muda de tamanho. Depois o
        /// canvas é reajustado à janela (responsivo), com o mínimo proporcional ao zoom.
        /// </summary>
        private void AplicarEscala(float nova, bool salvar = true)
        {
            nova = (float)Math.Round(Math.Max(EscalaMin, Math.Min(EscalaMax, nova)), 2);
            if (Math.Abs(nova - _escalaAtual) < 0.001f)
            {
                AtualizarLabelZoom();
                return;
            }

            float razao = nova / _escalaAtual;
            _viewport.SuspendLayout();
            _viewport.AutoScrollPosition = Point.Empty; // escala a partir da origem
            _raiz.Scale(new SizeF(razao, razao));        // posições e tamanhos
            Zoom.AplicarFontes(_raiz, nova);             // fontes (Scale não faz isso)
            _escalaAtual = nova;
            Zoom.Atual = nova;
            _viewport.ResumeLayout(true);
            AjustarCanvas();

            AtualizarLabelZoom();
            if (salvar)
                _config.SalvarValor("EscalaInterface", nova.ToString(CultureInfo.InvariantCulture));
        }

        private void AtualizarLabelZoom()
        {
            if (_lblZoom != null)
                _lblZoom.Text = $"{(int)Math.Round(_escalaAtual * 100)}%";
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            AjustarCanvas();
            var salvo = _config.ObterValor("EscalaInterface", "1.0");
            if (float.TryParse(salvo, NumberStyles.Float, CultureInfo.InvariantCulture, out var escala))
                AplicarEscala(escala, salvar: false);
            else
                AtualizarLabelZoom();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            // Atalhos: Ctrl + (aumenta), Ctrl - (diminui), Ctrl 0 (volta a 100%).
            if (e.Control)
            {
                if (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add)
                { AplicarEscala(_escalaAtual + EscalaPasso); e.Handled = e.SuppressKeyPress = true; return; }
                if (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract)
                { AplicarEscala(_escalaAtual - EscalaPasso); e.Handled = e.SuppressKeyPress = true; return; }
                if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0)
                { AplicarEscala(1.0f); e.Handled = e.SuppressKeyPress = true; return; }
            }
            base.OnKeyDown(e);
        }

        private void AdicionarBotao(string chave, string texto, Icone icone)
        {
            var botao = new SidebarButton { Text = texto, Icone = icone };
            botao.Click += (s, e) => Navegar(chave);
            _sidebar.Controls.Add(botao);
            _botoes[chave] = botao;
        }

        private void RegistrarTela(string chave, Func<Control> fabrica) => _fabricas[chave] = fabrica;

        public void Navegar(string chave)
        {
            if (!_telas.TryGetValue(chave, out var tela))
            {
                // A tela nasce no tamanho de projeto (TelaBase). Se há zoom, escala ANTES de
                // encaixar: assim fontes e posições ficam proporcionais e as âncoras
                // continuam coerentes quando ela é esticada para ocupar a área de conteúdo.
                tela = _fabricas[chave]();
                if (Math.Abs(_escalaAtual - 1.0f) > 0.001f)
                {
                    tela.Scale(new SizeF(_escalaAtual, _escalaAtual));
                    Zoom.AplicarFontes(tela, _escalaAtual);
                }
                tela.Dock = DockStyle.Fill;
                tela.Visible = false;
                _conteudo.Controls.Add(tela);
                _telas[chave] = tela;
            }

            if (_telaAtual != null && _botoes.ContainsKey(_telaAtual))
                _botoes[_telaAtual].Ativo = false;
            if (_botoes.ContainsKey(chave))
                _botoes[chave].Ativo = true;

            // Só a tela atual fica visível: as outras não recebem layout/pintura à toa
            // (menos trabalho para o computador da loja) e não "vazam" por trás.
            foreach (var outra in _telas.Values)
                if (outra != tela) outra.Visible = false;
            tela.Visible = true;
            tela.BringToFront();

            _telaAtual = chave;
            if (tela is IAtualizavel atualizavel)
                atualizavel.AtualizarDados();
        }

        /// <summary>Tela atualmente exibida (usado pelos testes automatizados de interface).</summary>
        public Control TelaAtual => _telaAtual != null && _telas.TryGetValue(_telaAtual, out var t) ? t : null;
    }

    /// <summary>Views que precisam recarregar dados toda vez que o usuário navega até elas.</summary>
    public interface IAtualizavel
    {
        void AtualizarDados();
    }
}
