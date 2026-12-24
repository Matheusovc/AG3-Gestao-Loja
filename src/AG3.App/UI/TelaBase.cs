using System.Drawing;
using System.Windows.Forms;

namespace AG3.App.UI
{
    /// <summary>
    /// Base de todas as telas do conteúdo principal.
    ///
    /// CAUSA-RAIZ do bug de redimensionamento: um UserControl nasce com 150x150 px. As
    /// telas montavam seus controles com coordenadas de um layout de ~1000x580 e âncoras
    /// (Anchor) ENQUANTO ainda tinham 150x150 — então o Windows Forms gravava distâncias
    /// negativas até a borda direita/inferior. Ao encaixar a tela na janela, as tabelas
    /// ficavam 260 a 850 px mais largas que a própria tela, em qualquer tamanho de janela.
    ///
    /// Aqui o tamanho de projeto é definido ANTES de as telas criarem seus controles (o
    /// construtor da base roda primeiro), exatamente como faria o designer do Visual
    /// Studio. Com isso as âncoras guardam as distâncias certas e as telas passam a
    /// esticar/encolher corretamente com a janela.
    /// </summary>
    public class TelaBase : UserControl
    {
        /// <summary>Tamanho para o qual as coordenadas das telas foram desenhadas.</summary>
        public static readonly Size TamanhoProjeto = new Size(1000, 580);

        public TelaBase()
        {
            AutoScaleMode = AutoScaleMode.None; // o zoom é controlado só pelo MainForm
            Size = TamanhoProjeto;
            BackColor = Theme.FundoConteudo;
            // Fonte do tema declarada já aqui: uma tela ainda não encaixada na janela herdaria
            // a fonte padrão do Windows (8,25pt), e o zoom partiria do tamanho errado.
            Font = Theme.FonteBase;
        }
    }

    internal static class Dialogo
    {
        /// <summary>Caixa simples para digitar um texto. Retorna null se cancelado.</summary>
        public static string PedirTexto(IWin32Window dono, string titulo, string rotulo, string valorInicial = "")
        {
            using (var f = new JanelaBase
            {
                Text = titulo,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Font = Theme.FonteBase,
                BackColor = Theme.Branco,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(16)
            })
            {
                var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
                t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                t.Controls.Add(new Label { Text = rotulo, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, 0);
                t.SetColumnSpan(t.GetControlFromPosition(0, 0), 2);
                var txt = new TextBox { Width = 340, Text = valorInicial ?? "", Margin = new Padding(0, 0, 0, 12) };
                t.Controls.Add(txt, 0, 1);
                t.SetColumnSpan(txt, 2);
                var ok = new BotaoAcao { Text = "Confirmar", DialogResult = DialogResult.OK, Margin = new Padding(0, 0, 8, 0) };
                var cancelar = new BotaoAcao(primario: false) { Text = "Cancelar", DialogResult = DialogResult.Cancel };
                t.Controls.Add(ok, 0, 2);
                t.Controls.Add(cancelar, 1, 2);
                f.Controls.Add(t);
                f.AcceptButton = ok;
                f.CancelButton = cancelar;
                f.Shown += (s, e) => { txt.Focus(); txt.SelectAll(); };
                return f.ShowDialog(dono) == DialogResult.OK ? txt.Text.Trim() : null;
            }
        }
    }
}
