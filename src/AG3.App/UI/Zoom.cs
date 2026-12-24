using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace AG3.App.UI
{
    /// <summary>
    /// Zoom da interface ("Tamanho da tela").
    ///
    /// CAUSA-RAIZ do bug do zoom: Control.Scale do Windows Forms escala posições e
    /// tamanhos, mas NÃO escala fontes. Como a altura de caixas de texto, listas e
    /// seletores vem da fonte, elas ficavam pequenas enquanto os painéis cresciam.
    ///
    /// Aqui as fontes são escaladas explicitamente a partir do tamanho ORIGINAL (100%) de
    /// cada controle — nunca do tamanho atual — então não há acúmulo de arredondamento ao
    /// clicar várias vezes em A+/A−. Fontes iguais são compartilhadas (cache), para não
    /// esgotar os recursos gráficos (GDI) do Windows num computador antigo.
    /// </summary>
    internal static class Zoom
    {
        /// <summary>Zoom atual (1 = 100%). Definido pelo MainForm.</summary>
        public static float Atual { get; set; } = 1f;

        private static readonly ConditionalWeakTable<Control, Font> FonteOriginal = new ConditionalWeakTable<Control, Font>();
        private static readonly ConditionalWeakTable<DataGridView, GradeOriginal> GradeBase = new ConditionalWeakTable<DataGridView, GradeOriginal>();
        private static readonly Dictionary<(string, float, FontStyle, GraphicsUnit), Font> Cache = new Dictionary<(string, float, FontStyle, GraphicsUnit), Font>();

        private class GradeOriginal
        {
            public Font Celula, Cabecalho;
            public int AlturaLinha, AlturaCabecalho;
        }

        /// <summary>Fonte com o tamanho multiplicado pelo fator (reutilizada do cache).</summary>
        public static Font Escalar(Font original, float fator, FontStyle? estilo = null)
        {
            if (original == null) return null;
            var tamanho = (float)Math.Round(original.Size * fator, 1);
            var chave = (original.FontFamily.Name, tamanho, estilo ?? original.Style, original.Unit);
            if (!Cache.TryGetValue(chave, out var fonte))
            {
                fonte = new Font(original.FontFamily, tamanho, chave.Item3, original.Unit);
                Cache[chave] = fonte;
            }
            return fonte;
        }

        /// <summary>
        /// Aplica o zoom às fontes de um controle e de tudo que está dentro dele. Na primeira
        /// vez que vê um controle, guarda a fonte atual dele como a fonte "de 100%".
        /// </summary>
        public static void AplicarFontes(Control raiz, float zoom)
        {
            if (raiz == null) return;
            // 1ª passada: registra a fonte "de 100%" de TODOS antes de mudar qualquer uma.
            // Controles que herdam a fonte do pai seriam escalados duas vezes se o pai
            // mudasse antes de o filho ser registrado.
            Percorrer(raiz, c =>
            {
                FonteOriginal.GetValue(c, x => x.Font);
                if (c is DataGridView g) RegistrarGrade(g);
            });
            // 2ª passada: aplica.
            Percorrer(raiz, c =>
            {
                FonteOriginal.TryGetValue(c, out var original);
                var alvo = Math.Abs(zoom - 1f) < 0.001f ? original : Escalar(original, zoom);
                if (alvo != null && (c.Font.Size != alvo.Size || c.Font.Style != alvo.Style || c.Font.Name != alvo.Name))
                    c.Font = alvo;
                if (c is DataGridView g) AplicarGrade(g, zoom);
            });
        }

        private static void Percorrer(Control c, Action<Control> acao)
        {
            acao(c);
            if (c is DataGridView || c is UpDownBase) return; // controles internos de edição: não
            if (c is Panel || c is UserControl || c is Form || c is GroupBox || c is SplitContainer)
                foreach (Control filho in c.Controls)
                    Percorrer(filho, acao);
        }

        private static GradeOriginal RegistrarGrade(DataGridView g) =>
            GradeBase.GetValue(g, x => new GradeOriginal
            {
                Celula = x.DefaultCellStyle.Font ?? x.Font,
                Cabecalho = x.ColumnHeadersDefaultCellStyle.Font ?? x.Font,
                AlturaLinha = x.RowTemplate.Height,
                AlturaCabecalho = x.ColumnHeadersHeight
            });

        private static void AplicarGrade(DataGridView g, float zoom)
        {
            var b = RegistrarGrade(g);
            g.DefaultCellStyle.Font = Escalar(b.Celula, zoom);
            g.ColumnHeadersDefaultCellStyle.Font = Escalar(b.Cabecalho, zoom);
            int altura = (int)Math.Round(b.AlturaLinha * zoom);
            g.RowTemplate.Height = altura;
            g.ColumnHeadersHeight = Math.Max(4, (int)Math.Round(b.AlturaCabecalho * zoom));
            foreach (DataGridViewRow linha in g.Rows)
                linha.Height = altura;
        }

        /// <summary>
        /// Aplica o zoom atual a uma janela de diálogo (cadastro, correção de venda...): escala
        /// tamanhos e fontes e, se ela ficar maior que a tela, limita à área disponível
        /// (os diálogos têm rolagem/layout flexível para isso).
        /// </summary>
        public static void AplicarEmJanela(Form janela)
        {
            if (Math.Abs(Atual - 1f) < 0.001f) return;
            janela.SuspendLayout();
            janela.Scale(new SizeF(Atual, Atual));
            AplicarFontes(janela, Atual);
            var area = Screen.FromControl(janela).WorkingArea;
            int maxW = (int)(area.Width * .96), maxH = (int)(area.Height * .94);
            if (janela.Width > maxW || janela.Height > maxH)
            {
                if (janela.MinimumSize.Width > maxW || janela.MinimumSize.Height > maxH)
                    janela.MinimumSize = new Size(Math.Min(janela.MinimumSize.Width, maxW), Math.Min(janela.MinimumSize.Height, maxH));
                janela.Size = new Size(Math.Min(janela.Width, maxW), Math.Min(janela.Height, maxH));
            }
            janela.ResumeLayout(true);
        }
    }

    /// <summary>Base das janelas de diálogo: aplica o zoom atual ao abrir e centraliza.</summary>
    public class JanelaBase : Form
    {
        public JanelaBase()
        {
            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.FonteBase;
        }

        protected override void OnLoad(EventArgs e)
        {
            Zoom.AplicarEmJanela(this);
            base.OnLoad(e);
            if (Owner != null) CenterToParent(); else CenterToScreen();
        }
    }
}
