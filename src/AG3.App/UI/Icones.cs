using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AG3.App.UI
{
    internal enum Icone
    {
        Nenhum, Casa, Caixa, Carrinho, Etiqueta, Recibo, Dinheiro, Relatorio, Engrenagem
    }

    /// <summary>
    /// Ícones desenhados pelo próprio programa com GDI+ (linhas e formas simples).
    /// Antes os ícones eram emojis (🛒 🏷️ 🧾...), que dependem da fonte de emoji do
    /// Windows: no Windows 8.1 vários deles não existem e aparecem como quadrados vazios.
    /// Desenhando aqui não há dependência de fonte nem de arquivo, funciona igual em
    /// qualquer Windows e acompanha o zoom (o tamanho vem do retângulo recebido).
    /// </summary>
    internal static class Icones
    {
        public static void Desenhar(Graphics g, Icone icone, RectangleF r, Color cor)
        {
            if (icone == Icone.Nenhum || r.Width < 4) return;

            var estadoAnterior = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = r.Width;
            float x = r.X, y = r.Y;
            using (var pen = new Pen(cor, Math.Max(1.4f, s / 11f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var brush = new SolidBrush(cor))
            {
                switch (icone)
                {
                    case Icone.Casa:
                        g.DrawPolygon(pen, new[] { P(x, y, s, .08f, .50f), P(x, y, s, .50f, .10f), P(x, y, s, .92f, .50f) });
                        g.DrawRectangle(pen, x + s * .20f, y + s * .48f, s * .60f, s * .42f);
                        g.FillRectangle(brush, x + s * .42f, y + s * .64f, s * .16f, s * .26f);
                        break;

                    case Icone.Caixa: // estoque: caixa de papelão
                        g.DrawRectangle(pen, x + s * .10f, y + s * .30f, s * .80f, s * .58f);
                        g.DrawLine(pen, P(x, y, s, .10f, .30f), P(x, y, s, .22f, .12f));
                        g.DrawLine(pen, P(x, y, s, .22f, .12f), P(x, y, s, .78f, .12f));
                        g.DrawLine(pen, P(x, y, s, .78f, .12f), P(x, y, s, .90f, .30f));
                        g.DrawLine(pen, P(x, y, s, .50f, .12f), P(x, y, s, .50f, .52f));
                        break;

                    case Icone.Carrinho:
                        g.DrawLines(pen, new[] { P(x, y, s, .04f, .14f), P(x, y, s, .20f, .14f), P(x, y, s, .32f, .66f), P(x, y, s, .84f, .66f), P(x, y, s, .94f, .30f), P(x, y, s, .24f, .30f) });
                        g.FillEllipse(brush, x + s * .30f, y + s * .76f, s * .14f, s * .14f);
                        g.FillEllipse(brush, x + s * .72f, y + s * .76f, s * .14f, s * .14f);
                        break;

                    case Icone.Etiqueta: // venda sem cadastro
                        g.DrawPolygon(pen, new[] { P(x, y, s, .10f, .14f), P(x, y, s, .52f, .14f), P(x, y, s, .92f, .54f), P(x, y, s, .54f, .92f), P(x, y, s, .10f, .50f) });
                        g.FillEllipse(brush, x + s * .24f, y + s * .27f, s * .14f, s * .14f);
                        break;

                    case Icone.Recibo: // histórico de vendas
                        g.DrawLines(pen, new[]
                        {
                            P(x, y, s, .22f, .08f), P(x, y, s, .78f, .08f), P(x, y, s, .78f, .92f),
                            P(x, y, s, .68f, .84f), P(x, y, s, .59f, .92f), P(x, y, s, .50f, .84f),
                            P(x, y, s, .41f, .92f), P(x, y, s, .32f, .84f), P(x, y, s, .22f, .92f), P(x, y, s, .22f, .08f)
                        });
                        g.DrawLine(pen, P(x, y, s, .34f, .30f), P(x, y, s, .66f, .30f));
                        g.DrawLine(pen, P(x, y, s, .34f, .46f), P(x, y, s, .66f, .46f));
                        g.DrawLine(pen, P(x, y, s, .34f, .62f), P(x, y, s, .56f, .62f));
                        break;

                    case Icone.Dinheiro: // fechamento de caixa: cédula
                        g.DrawRectangle(pen, x + s * .06f, y + s * .24f, s * .88f, s * .52f);
                        g.DrawEllipse(pen, x + s * .38f, y + s * .36f, s * .24f, s * .28f);
                        g.FillEllipse(brush, x + s * .14f, y + s * .46f, s * .08f, s * .08f);
                        g.FillEllipse(brush, x + s * .78f, y + s * .46f, s * .08f, s * .08f);
                        break;

                    case Icone.Relatorio: // gráfico de barras
                        g.DrawLine(pen, P(x, y, s, .12f, .10f), P(x, y, s, .12f, .88f));
                        g.DrawLine(pen, P(x, y, s, .12f, .88f), P(x, y, s, .92f, .88f));
                        g.FillRectangle(brush, x + s * .24f, y + s * .56f, s * .14f, s * .26f);
                        g.FillRectangle(brush, x + s * .46f, y + s * .36f, s * .14f, s * .46f);
                        g.FillRectangle(brush, x + s * .68f, y + s * .18f, s * .14f, s * .64f);
                        break;

                    case Icone.Engrenagem:
                        float cx = x + s / 2f, cy = y + s / 2f;
                        using (var penDente = new Pen(cor, s * .16f))
                        {
                            for (int i = 0; i < 8; i++)
                            {
                                double a = i * Math.PI / 4;
                                g.DrawLine(penDente,
                                    (float)(cx + Math.Cos(a) * s * .26f), (float)(cy + Math.Sin(a) * s * .26f),
                                    (float)(cx + Math.Cos(a) * s * .42f), (float)(cy + Math.Sin(a) * s * .42f));
                            }
                        }
                        g.DrawEllipse(pen, cx - s * .28f, cy - s * .28f, s * .56f, s * .56f);
                        g.DrawEllipse(pen, cx - s * .11f, cy - s * .11f, s * .22f, s * .22f);
                        break;
                }
            }
            g.SmoothingMode = estadoAnterior;
        }

        private static PointF P(float x, float y, float s, float fx, float fy) => new PointF(x + s * fx, y + s * fy);
    }
}
