using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using AG3.Core.Models;
using AG3.Data.Repositories;
using AG3.Reports;

namespace AG3.App.UI
{
    internal static class Formato
    {
        private static readonly CultureInfo PtBr = new CultureInfo("pt-BR");

        /// <summary>
        /// Lê um valor em reais digitado pelo usuário: aceita "134,90", "134.90",
        /// "R$ 1.234,90". Não depende da configuração regional do Windows da loja.
        /// </summary>
        public static bool TentarLerValor(string texto, out decimal valor)
        {
            valor = 0;
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var t = texto.Replace("R$", "").Trim();

            // Só ponto e nenhuma vírgula ("134.90"): trata o ponto como decimal.
            if (t.Contains(".") && !t.Contains(",") && t.IndexOf('.') == t.LastIndexOf('.'))
                return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);

            return decimal.TryParse(t, NumberStyles.Number, PtBr, out valor);
        }
    }

    internal static class Recibo
    {
        public static string PastaRecibos =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Recibos AG3");

        /// <summary>Pergunta "emitir recibo?" e, se sim, gera o PDF em Downloads\Recibos AG3 e abre.</summary>
        public static void PerguntarEEmitir(IWin32Window dono, Venda venda)
        {
            var resposta = MessageBox.Show(dono,
                "EMITIR RECIBO DO CLIENTE?\n\nO arquivo é salvo na pasta Downloads\\Recibos AG3 para você encaminhar ao cliente.",
                "AG3", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (resposta == DialogResult.Yes)
                Gerar(dono, venda, abrir: true);
        }

        public static string Gerar(IWin32Window dono, Venda venda, bool abrir)
        {
            try
            {
                var loja = new ConfiguracaoRepository().ObterLojaConfig();
                var caminho = new ReciboPdfService().GerarArquivo(venda, loja, PastaRecibos, MainForm.CaminhoLogo);
                if (abrir)
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true }); }
                    catch
                    {
                        // Sem leitor de PDF instalado: o arquivo existe, só avisamos onde está.
                        MessageBox.Show(dono, "Recibo salvo em:\n" + caminho + "\n\n(Não foi possível abrir automaticamente — verifique se há um leitor de PDF instalado.)",
                            "AG3", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                return caminho;
            }
            catch (Exception ex)
            {
                MessageBox.Show(dono, "Não foi possível gerar o recibo em PDF:\n" + ex.Message, "AG3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }
    }
}
