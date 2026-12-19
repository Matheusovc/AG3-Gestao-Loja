using System.Drawing;
using System.Windows.Forms;

namespace AG3.App.UI
{
    /// <summary>
    /// Botão de navegação da sidebar: flat, sem efeitos pesados, com indicador amarelo
    /// de item ativo à esquerda.
    /// </summary>
    internal class SidebarButton : Button
    {
        private bool _ativo;

        public bool Ativo
        {
            get => _ativo;
            set { _ativo = value; AtualizarEstilo(); Invalidate(); }
        }

        public SidebarButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TextAlign = ContentAlignment.MiddleLeft;
            Padding = new Padding(22, 0, 0, 0);
            Height = 44;
            Dock = DockStyle.Top;
            Font = Theme.FonteBase;
            Cursor = Cursors.Hand;
            TabStop = false;
            AtualizarEstilo();
        }

        private void AtualizarEstilo()
        {
            if (_ativo)
            {
                BackColor = Theme.PretoClaro;
                ForeColor = Theme.Amarelo;
                Font = Theme.FonteNegrito;
            }
            else
            {
                BackColor = Theme.Preto;
                ForeColor = Theme.TextoClaro;
                Font = Theme.FonteBase;
            }
            FlatAppearance.MouseOverBackColor = Theme.PretoClaro;
            FlatAppearance.MouseDownBackColor = Theme.PretoClaro;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_ativo)
            {
                using (var faixa = new SolidBrush(Theme.Amarelo))
                    e.Graphics.FillRectangle(faixa, 0, 0, 4, Height);
            }
        }
    }
}
