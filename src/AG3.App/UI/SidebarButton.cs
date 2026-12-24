using System.Drawing;
using System.Windows.Forms;

namespace AG3.App.UI
{
    /// <summary>
    /// Botão de navegação da sidebar, desenhado inteiramente pelo programa (fundo, faixa
    /// amarela do item ativo, ícone e texto). Não depende de emoji nem de tema do Windows,
    /// então fica igual no Windows 8.1 e no 11, e acompanha o zoom (tudo é proporcional
    /// à altura/fonte atuais do botão).
    /// </summary>
    internal class SidebarButton : Button
    {
        private bool _ativo;
        private bool _mouseSobre;

        public Icone Icone { get; set; }

        public bool Ativo
        {
            get => _ativo;
            set
            {
                if (_ativo == value) return;
                _ativo = value;
                // Não troca a propriedade Font (isso desfaria o zoom): o negrito do item
                // ativo é aplicado só na hora de desenhar, no tamanho atual da fonte.
                Invalidate();
            }
        }

        public SidebarButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Height = 44;
            Dock = DockStyle.Top;
            Font = Theme.FonteBase;
            Cursor = Cursors.Hand;
            TabStop = false;
            BackColor = Theme.Preto;
        }

        // Sem o retângulo de foco que o Windows 8.1 desenha em botões clicados.
        protected override bool ShowFocusCues => false;

        protected override void OnMouseEnter(System.EventArgs e) { _mouseSobre = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(System.EventArgs e) { _mouseSobre = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var fundo = _ativo || _mouseSobre ? Theme.PretoClaro : Theme.Preto;
            var corTexto = _ativo ? Theme.Amarelo : Theme.TextoClaro;
            g.Clear(fundo);

            float h = Height;
            if (_ativo)
            {
                using (var faixa = new SolidBrush(Theme.Amarelo))
                    g.FillRectangle(faixa, 0, 0, System.Math.Max(3f, h * .09f), h);
            }

            float tamIcone = h * .44f;
            float xIcone = h * .48f;
            Icones.Desenhar(g, Icone, new RectangleF(xIcone, (h - tamIcone) / 2f, tamIcone, tamIcone), corTexto);

            int xTexto = (int)(xIcone + tamIcone + h * .30f);
            var area = new Rectangle(xTexto, 0, Width - xTexto - 4, Height);
            var fonte = _ativo ? Zoom.Escalar(Font, 1f, FontStyle.Bold) : Font;
            TextRenderer.DrawText(g, Text, fonte, area, corTexto,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
