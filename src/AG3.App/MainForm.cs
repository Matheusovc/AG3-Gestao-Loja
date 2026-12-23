using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AG3.App.Forms;
using AG3.App.UI;
using AG3.Data.Repositories;

namespace AG3.App
{
    public class MainForm : Form
    {
        private readonly Panel _sidebar = new Panel();
        private readonly Panel _conteudo = new Panel();
        private readonly Dictionary<string, SidebarButton> _botoes = new Dictionary<string, SidebarButton>();
        private readonly Dictionary<string, Control> _telas = new Dictionary<string, Control>();
        private readonly Dictionary<string, Func<Control>> _fabricas = new Dictionary<string, Func<Control>>();
        private string _telaAtual;

        public static string CaminhoLogo { get; private set; }

        public MainForm()
        {
            Text = "AG3 — Gestão da Loja";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1100, 650);
            Size = new Size(1280, 760);
            BackColor = Theme.FundoConteudo;
            Font = Theme.FonteBase;
            Icon = CarregarIcone();

            ResolverCaminhoLogo();
            MontarSidebar();

            _conteudo.Dock = DockStyle.Fill;
            _conteudo.BackColor = Theme.FundoConteudo;
            _conteudo.Padding = new Padding(24);
            Controls.Add(_conteudo);
            Controls.Add(_sidebar);

            RegistrarTela("Dashboard", "Dashboard", () => new DashboardView());
            RegistrarTela("Estoque", "Estoque", () => new EstoqueView());
            RegistrarTela("NovaVenda", "Nova Venda", () => new VendaView());
            RegistrarTela("VendaAvulsa", "Venda sem Cadastro", () => new VendaAvulsaView());
            RegistrarTela("Historico", "Histórico de Vendas", () => new HistoricoVendasView());
            RegistrarTela("Fechamento", "Fechamento de Caixa", () => new FechamentoCaixaView());
            RegistrarTela("Relatorios", "Relatórios", () => new RelatoriosView());
            RegistrarTela("Configuracoes", "Configurações", () => new ConfiguracoesView());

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
            _sidebar.Width = 230;
            _sidebar.BackColor = Theme.Preto;

            var painelTopo = new Panel { Dock = DockStyle.Top, Height = 90, BackColor = Theme.Preto };
            if (CaminhoLogo != null)
            {
                var imagem = new PictureBox
                {
                    Image = Image.FromFile(CaminhoLogo),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Dock = DockStyle.Fill,
                    Padding = new Padding(16)
                };
                painelTopo.Controls.Add(imagem);
            }
            else
            {
                var marca = new Label
                {
                    Text = "AG3",
                    Dock = DockStyle.Fill,
                    ForeColor = Theme.Amarelo,
                    Font = new Font("Segoe UI", 26f, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleCenter
                };
                painelTopo.Controls.Add(marca);
            }
            _sidebar.Controls.Add(painelTopo);

            // Botões adicionados em ordem inversa por causa do Dock = Top (empilha de cima para baixo).
            AdicionarBotao("Configuracoes", "⚙  Configurações");
            AdicionarBotao("Relatorios", "📄  Relatórios");
            AdicionarBotao("Fechamento", "💰  Fechamento de Caixa");
            AdicionarBotao("Historico", "🧾  Histórico de Vendas");
            AdicionarBotao("VendaAvulsa", "🏷️  Venda sem Cadastro");
            AdicionarBotao("NovaVenda", "🛒  Nova Venda");
            AdicionarBotao("Estoque", "📦  Estoque");
            AdicionarBotao("Dashboard", "🏠  Dashboard");

            _sidebar.Controls.SetChildIndex(painelTopo, _sidebar.Controls.Count - 1);
        }

        private void AdicionarBotao(string chave, string texto)
        {
            var botao = new SidebarButton { Text = texto };
            botao.Click += (s, e) => Navegar(chave);
            _sidebar.Controls.Add(botao);
            _botoes[chave] = botao;
        }

        private void RegistrarTela(string chave, string titulo, Func<Control> fabrica)
        {
            _fabricas[chave] = fabrica;
        }

        public void Navegar(string chave)
        {
            if (!_telas.TryGetValue(chave, out var tela))
            {
                tela = _fabricas[chave]();
                tela.Dock = DockStyle.Fill;
                _telas[chave] = tela;
                _conteudo.Controls.Add(tela);
            }

            if (_telaAtual != null && _botoes.ContainsKey(_telaAtual))
                _botoes[_telaAtual].Ativo = false;

            if (_botoes.ContainsKey(chave))
                _botoes[chave].Ativo = true;

            tela.BringToFront();
            if (tela is IAtualizavel atualizavel)
                atualizavel.AtualizarDados();

            _telaAtual = chave;
        }
    }

    /// <summary>Views que precisam recarregar dados toda vez que o usuário navega até elas.</summary>
    public interface IAtualizavel
    {
        void AtualizarDados();
    }
}
