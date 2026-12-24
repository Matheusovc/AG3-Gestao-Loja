using System.Drawing;
using System.Windows.Forms;

namespace AG3.App.UI
{
    /// <summary>Painel branco com borda sutil, usado como "card" no conteúdo das telas.</summary>
    internal class CardPanel : Panel
    {
        public CardPanel()
        {
            BackColor = Theme.Branco;
            Padding = new Padding(16);
            BorderStyle = BorderStyle.None;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var caneta = new Pen(Theme.Borda))
                e.Graphics.DrawRectangle(caneta, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>Botão de ação primária (amarelo) ou secundária (contorno), flat, sem animações.</summary>
    internal class BotaoAcao : Button
    {
        public BotaoAcao(bool primario = true)
        {
            FlatStyle = FlatStyle.Flat;
            Height = 36;
            Font = Theme.FonteNegrito;
            Cursor = Cursors.Hand;
            Padding = new Padding(10, 0, 10, 0);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimumSize = new Size(110, 36);

            if (primario)
            {
                BackColor = Theme.Amarelo;
                ForeColor = Theme.Preto;
                FlatAppearance.BorderSize = 0;
                FlatAppearance.MouseOverBackColor = Theme.AmareloEscuro;
            }
            else
            {
                BackColor = Theme.Branco;
                ForeColor = Theme.Preto;
                FlatAppearance.BorderSize = 1;
                FlatAppearance.BorderColor = Theme.Preto;
                FlatAppearance.MouseOverBackColor = Theme.FundoConteudo;
            }
        }
    }

    internal static class GridEstilo
    {
        public static void Aplicar(DataGridView grid)
        {
            grid.BorderStyle = BorderStyle.None;
            grid.BackgroundColor = Theme.Branco;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Theme.Borda;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.RowTemplate.Height = 30;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Preto;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Amarelo;
            // Sem isto, o cabeçalho da coluna da célula selecionada assume a cor de destaque
            // do Windows (azul-ciano no Windows 8.1), como apareceu no computador da loja.
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Preto;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Amarelo;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.FonteNegrito;
            grid.ColumnHeadersHeight = 34;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Amarelo;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Preto;
            grid.DefaultCellStyle.Font = Theme.FonteBase;
            grid.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
        }
    }
}
