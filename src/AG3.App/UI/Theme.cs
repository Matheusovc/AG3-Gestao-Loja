using System.Drawing;

namespace AG3.App.UI
{
    /// <summary>
    /// Paleta e fontes da identidade visual da AG3 (preto / amarelo / branco).
    /// Centralizado aqui para trocar cores/fontes num único lugar.
    /// </summary>
    internal static class Theme
    {
        public static readonly Color Preto = Color.FromArgb(18, 18, 18);
        public static readonly Color PretoClaro = Color.FromArgb(32, 32, 32);
        public static readonly Color Amarelo = Color.FromArgb(255, 198, 0);
        public static readonly Color AmareloEscuro = Color.FromArgb(214, 166, 0);
        public static readonly Color Branco = Color.White;
        public static readonly Color FundoConteudo = Color.FromArgb(244, 244, 244);
        public static readonly Color TextoClaro = Color.FromArgb(235, 235, 235);
        public static readonly Color TextoSecundario = Color.FromArgb(110, 110, 110);
        public static readonly Color Vermelho = Color.FromArgb(200, 40, 40);
        public static readonly Color Verde = Color.FromArgb(30, 140, 70);
        public static readonly Color Borda = Color.FromArgb(222, 222, 222);

        public static readonly Font FonteBase = new Font("Segoe UI", 9.5f);
        public static readonly Font FonteTitulo = new Font("Segoe UI", 16f, FontStyle.Bold);
        public static readonly Font FonteSubtitulo = new Font("Segoe UI", 11f, FontStyle.Bold);
        public static readonly Font FonteNegrito = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font FonteGrande = new Font("Segoe UI", 20f, FontStyle.Bold);
    }
}
