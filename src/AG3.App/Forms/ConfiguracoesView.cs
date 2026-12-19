using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AG3.App.UI;
using AG3.Core.Models;
using AG3.Data;
using AG3.Data.Repositories;

namespace AG3.App.Forms
{
    public class ConfiguracoesView : UserControl, IAtualizavel
    {
        private readonly ConfiguracaoRepository _configRepo = new ConfiguracaoRepository();
        private readonly BackupService _backupService = new BackupService();

        private TextBox _txtNome, _txtEndereco, _txtTelefone, _txtCnpj, _txtPastaBackup;
        private NumericUpDown _numEstoqueMinimo, _numDiasBackup;
        private ListBox _lstBackups;

        public ConfiguracoesView()
        {
            BackColor = Theme.FundoConteudo;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            MontarLayout();
        }

        private void MontarLayout()
        {
            Controls.Add(new Label { Text = "Configurações", Font = Theme.FonteTitulo, AutoSize = true, Location = new Point(0, 0) });

            var cardLoja = new CardPanel { Location = new Point(0, 50), Size = new Size(460, 400) };
            Controls.Add(cardLoja);
            cardLoja.Controls.Add(new Label { Text = "Dados da loja (usados no recibo)", Font = Theme.FonteSubtitulo, Location = new Point(16, 12), AutoSize = true });

            int y = 50;
            _txtNome = CampoCard(cardLoja, "Nome da loja", ref y);
            _txtEndereco = CampoCard(cardLoja, "Endereço", ref y);
            _txtTelefone = CampoCard(cardLoja, "Telefone", ref y);
            _txtCnpj = CampoCard(cardLoja, "CNPJ", ref y);

            cardLoja.Controls.Add(new Label { Text = "Estoque mínimo padrão (sugestão p/ novos produtos)", Location = new Point(16, y), AutoSize = true });
            _numEstoqueMinimo = new NumericUpDown { Location = new Point(16, y + 18), Width = 420, Minimum = 0, Maximum = 999 };
            cardLoja.Controls.Add(_numEstoqueMinimo);
            y += 54;

            var btnSalvar = new BotaoAcao { Text = "Salvar configurações", Location = new Point(16, y) };
            btnSalvar.Click += (s, e) => SalvarLoja();
            cardLoja.Controls.Add(btnSalvar);

            var cardBackup = new CardPanel { Location = new Point(480, 50), Size = new Size(460, 330), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom };
            Controls.Add(cardBackup);
            cardBackup.Controls.Add(new Label { Text = "Backup e restauração", Font = Theme.FonteSubtitulo, Location = new Point(16, 12), AutoSize = true });
            cardBackup.Controls.Add(new Label
            {
                Text = $"Banco de dados: {Database.CaminhoArquivo}",
                Location = new Point(16, 40),
                AutoSize = false,
                Size = new Size(420, 30),
                ForeColor = Theme.TextoSecundario
            });

            cardBackup.Controls.Add(new Label { Text = "Pasta extra de backup (ex.: pendrive, opcional)", Location = new Point(16, 76), AutoSize = true });
            _txtPastaBackup = new TextBox { Location = new Point(16, 94), Width = 300 };
            cardBackup.Controls.Add(_txtPastaBackup);
            var btnEscolherPasta = new BotaoAcao(primario: false) { Text = "Escolher...", Location = new Point(322, 92) };
            btnEscolherPasta.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog())
                    if (dlg.ShowDialog() == DialogResult.OK) _txtPastaBackup.Text = dlg.SelectedPath;
            };
            cardBackup.Controls.Add(btnEscolherPasta);

            cardBackup.Controls.Add(new Label { Text = "Manter backups por quantos dias", Location = new Point(16, 128), AutoSize = true });
            _numDiasBackup = new NumericUpDown { Location = new Point(16, 146), Width = 100, Minimum = 1, Maximum = 3650, Value = 30 };
            cardBackup.Controls.Add(_numDiasBackup);

            var btnBackupAgora = new BotaoAcao { Text = "Fazer backup agora", Location = new Point(16, 182) };
            btnBackupAgora.Click += (s, e) => FazerBackupAgora();
            cardBackup.Controls.Add(btnBackupAgora);

            var btnRestaurar = new BotaoAcao(primario: false) { Text = "Restaurar de um arquivo..." };
            btnRestaurar.Location = new Point(160, 182);
            btnRestaurar.Click += (s, e) => Restaurar();
            cardBackup.Controls.Add(btnRestaurar);

            cardBackup.Controls.Add(new Label { Text = "Backups existentes:", Location = new Point(16, 226), AutoSize = true });
            _lstBackups = new ListBox { Location = new Point(16, 246), Size = new Size(420, 70) };
            cardBackup.Controls.Add(_lstBackups);
        }

        private TextBox CampoCard(Control pai, string rotulo, ref int y)
        {
            pai.Controls.Add(new Label { Text = rotulo, Location = new Point(16, y), AutoSize = true, ForeColor = Theme.TextoSecundario });
            var txt = new TextBox { Location = new Point(16, y + 18), Width = 420 };
            pai.Controls.Add(txt);
            y += 54;
            return txt;
        }

        private void CarregarTudo()
        {
            var config = _configRepo.ObterLojaConfig();
            _txtNome.Text = config.NomeLoja;
            _txtEndereco.Text = config.Endereco;
            _txtTelefone.Text = config.Telefone;
            _txtCnpj.Text = config.Cnpj;
            _numEstoqueMinimo.Value = config.EstoqueMinimoPadrao;
            _txtPastaBackup.Text = config.PastaBackup;
            _numDiasBackup.Value = config.DiasManterBackup;

            CarregarListaBackups();
        }

        private void CarregarListaBackups()
        {
            _lstBackups.Items.Clear();
            foreach (var arquivo in _backupService.ListarBackups())
                _lstBackups.Items.Add($"{arquivo.LastWriteTime:dd/MM/yyyy HH:mm} — {arquivo.Name}");
        }

        private void SalvarLoja()
        {
            var config = new LojaConfig
            {
                NomeLoja = string.IsNullOrWhiteSpace(_txtNome.Text) ? "AG3" : _txtNome.Text.Trim(),
                Endereco = _txtEndereco.Text.Trim(),
                Telefone = _txtTelefone.Text.Trim(),
                Cnpj = _txtCnpj.Text.Trim(),
                EstoqueMinimoPadrao = (int)_numEstoqueMinimo.Value,
                PastaBackup = _txtPastaBackup.Text.Trim(),
                DiasManterBackup = (int)_numDiasBackup.Value
            };
            _configRepo.SalvarLojaConfig(config);
            MessageBox.Show("Configurações salvas.", "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void FazerBackupAgora()
        {
            try
            {
                var pastaExtra = string.IsNullOrWhiteSpace(_txtPastaBackup.Text) ? null : _txtPastaBackup.Text.Trim();
                var caminho = _backupService.CriarBackup(pastaExtra);
                _backupService.LimparBackupsAntigos((int)_numDiasBackup.Value);
                CarregarListaBackups();
                MessageBox.Show("Backup criado em:\n" + caminho, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao gerar backup:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Restaurar()
        {
            using (var dlg = new OpenFileDialog { Filter = "Banco de dados AG3 (*.db)|*.db", InitialDirectory = Database.PastaBackups })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;

                var confirmar = MessageBox.Show(
                    "Isso vai substituir TODOS os dados atuais pelo conteúdo do backup escolhido.\n" +
                    "Uma cópia de segurança do banco atual será feita antes, por precaução.\n\n" +
                    "Deseja continuar?",
                    "AG3 — Confirmar restauração", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirmar != DialogResult.Yes) return;

                try
                {
                    _backupService.Restaurar(dlg.FileName);
                    MessageBox.Show(
                        "Backup restaurado com sucesso. O AG3 será fechado — abra o programa novamente para continuar.",
                        "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Application.Exit();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Falha ao restaurar:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public void AtualizarDados() => CarregarTudo();
    }
}
