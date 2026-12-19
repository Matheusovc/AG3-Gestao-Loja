using System.IO;
using AG3.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace AG3.Reports
{
    /// <summary>
    /// Gera o relatório de fechamento de caixa de um dia em página A4 — documento interno
    /// de conferência financeira (não é um recibo de cliente, pode ser mais detalhado).
    /// </summary>
    public class FechamentoPdfService
    {
        public string GerarArquivo(FechamentoCaixa fechamento, LojaConfig loja, string pastaDestino)
        {
            Directory.CreateDirectory(pastaDestino);
            var caminho = Path.Combine(pastaDestino, $"fechamento_{fechamento.Data:yyyy-MM-dd}.pdf");
            using (var doc = Gerar(fechamento, loja))
            {
                doc.Save(caminho);
            }
            return caminho;
        }

        public PdfDocument Gerar(FechamentoCaixa f, LojaConfig loja)
        {
            var doc = new PdfDocument();
            var pagina = doc.AddPage();
            pagina.Size = PdfSharp.PageSize.A4;

            var fonteTitulo = new XFont("Arial", 18, XFontStyleEx.Bold);
            var fonteSubtitulo = new XFont("Arial", 11, XFontStyleEx.Regular);
            var fonteSecao = new XFont("Arial", 13, XFontStyleEx.Bold);
            var fonteLabel = new XFont("Arial", 11, XFontStyleEx.Regular);
            var fonteValor = new XFont("Arial", 11, XFontStyleEx.Bold);
            var fonteDestaque = new XFont("Arial", 15, XFontStyleEx.Bold);

            using (var gfx = XGraphics.FromPdfPage(pagina))
            {
                double margem = 50;
                double largura = pagina.Width.Point - 2 * margem;
                double y = 45;

                // Faixa amarela com o nome da loja (identidade visual AG3)
                gfx.DrawRectangle(new XSolidBrush(XColor.FromArgb(255, 198, 0)), 0, 0, pagina.Width.Point, 70);
                gfx.DrawString((loja?.NomeLoja ?? "AG3").ToUpperInvariant(), fonteTitulo, XBrushes.Black, new XPoint(margem, 45));
                gfx.DrawString("Relatório de Fechamento de Caixa", fonteSubtitulo, XBrushes.Black, new XPoint(margem, 63));

                y = 100;
                gfx.DrawString($"Data: {f.Data:dd/MM/yyyy}", fonteSecao, XBrushes.Black, new XPoint(margem, y));
                y += 18;
                gfx.DrawString($"Fechado em: {f.FechadoEm:dd/MM/yyyy HH:mm}", fonteLabel, XBrushes.Gray, new XPoint(margem, y));
                y += 35;

                Linha(gfx, margem, largura, ref y, "Quantidade de vendas", f.QuantidadeVendas.ToString(), fonteLabel, fonteValor);
                Linha(gfx, margem, largura, ref y, "Total em Dinheiro", $"R$ {f.TotalDinheiro:0.00}", fonteLabel, fonteValor);
                Linha(gfx, margem, largura, ref y, "Total em Pix", $"R$ {f.TotalPix:0.00}", fonteLabel, fonteValor);
                Linha(gfx, margem, largura, ref y, "Total em Cartão de Débito", $"R$ {f.TotalDebito:0.00}", fonteLabel, fonteValor);
                Linha(gfx, margem, largura, ref y, "Total em Cartão de Crédito", $"R$ {f.TotalCredito:0.00}", fonteLabel, fonteValor);

                y += 10;
                gfx.DrawLine(XPens.Black, margem, y, margem + largura, y);
                y += 25;

                gfx.DrawString("FATURAMENTO TOTAL", fonteSecao, XBrushes.Black, new XPoint(margem, y));
                gfx.DrawString($"R$ {f.FaturamentoTotal:0.00}", fonteDestaque, XBrushes.Black,
                    new XRect(margem, y - 16, largura, 24), XStringFormats.TopRight);
                y += 30;

                Linha(gfx, margem, largura, ref y, "(-) Custo dos produtos vendidos", $"R$ {f.CustoTotal:0.00}", fonteLabel, fonteValor);
                y += 8;
                gfx.DrawLine(XPens.Black, margem, y, margem + largura, y);
                y += 25;

                gfx.DrawString("LUCRO BRUTO ESTIMADO", fonteSecao, XBrushes.Black, new XPoint(margem, y));
                gfx.DrawString($"R$ {f.LucroBruto:0.00}", fonteDestaque, new XSolidBrush(XColor.FromArgb(150, 110, 0)),
                    new XRect(margem, y - 16, largura, 24), XStringFormats.TopRight);
                y += 40;

                if (!string.IsNullOrWhiteSpace(f.Observacoes))
                {
                    gfx.DrawString("Observações:", fonteSecao, XBrushes.Black, new XPoint(margem, y));
                    y += 18;
                    gfx.DrawString(f.Observacoes, fonteLabel, XBrushes.Black, new XRect(margem, y, largura, 100), XStringFormats.TopLeft);
                }

                gfx.DrawString("Faturamento = total vendido. Lucro bruto = faturamento menos o custo dos produtos (não inclui despesas fixas).",
                    new XFont("Arial", 8, XFontStyleEx.Italic), XBrushes.Gray,
                    new XRect(margem, pagina.Height.Point - 40, largura, 20), XStringFormats.BottomLeft);
            }

            return doc;
        }

        private void Linha(XGraphics gfx, double margem, double largura, ref double y, string label, string valor, XFont fonteLabel, XFont fonteValor)
        {
            gfx.DrawString(label, fonteLabel, XBrushes.Black, new XPoint(margem, y));
            gfx.DrawString(valor, fonteValor, XBrushes.Black, new XRect(margem, y - 14, largura, 20), XStringFormats.TopRight);
            y += 24;
        }
    }
}
