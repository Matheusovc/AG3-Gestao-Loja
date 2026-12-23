using System;
using System.IO;
using AG3.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace AG3.Reports
{
    /// <summary>
    /// Gera o recibo de venda em formato de bobina térmica (~80mm de largura), no estilo
    /// de um comprovante de loja. A altura da página é calculada dinamicamente conforme a
    /// quantidade de itens da venda.
    /// </summary>
    public class ReciboPdfService
    {
        private const double LarguraMm = 80;
        private const double MargemMm = 4;
        private const double PontosPorMm = 72.0 / 25.4;

        private static double Mm(double mm) => mm * PontosPorMm;

        public string GerarArquivo(Venda venda, LojaConfig loja, string pastaDestino, string caminhoLogo = null)
        {
            Directory.CreateDirectory(pastaDestino);
            var caminho = Path.Combine(pastaDestino, $"recibo_{venda.NumeroVenda}.pdf");
            using (var doc = Gerar(venda, loja, caminhoLogo))
            {
                doc.Save(caminho);
            }
            return caminho;
        }

        public PdfDocument Gerar(Venda venda, LojaConfig loja, string caminhoLogo = null)
        {
            double largura = Mm(LarguraMm);
            double margem = Mm(MargemMm);
            double larguraUtil = largura - 2 * margem;

            var fonteTitulo = new XFont("Arial", 13, XFontStyleEx.Bold);
            var fonteNormal = new XFont("Arial", 8, XFontStyleEx.Regular);
            var fonteNegrito = new XFont("Arial", 8, XFontStyleEx.Bold);
            var fonteGrande = new XFont("Arial", 10, XFontStyleEx.Bold);

            // Altura estimada: cabeçalho + divisores + 1 linha por item (2 linhas se nome longo) + totais + pagamentos + rodapé
            double alturaLogo = caminhoLogo != null && File.Exists(caminhoLogo) ? Mm(18) : 0;
            double alturaCabecalho = alturaLogo + Mm(28);
            double alturaPorItem = Mm(9);
            double alturaItens = 0;
            foreach (var item in venda.Itens)
                alturaItens += MedirLinhasNome(item.NomeProduto) > 1 ? alturaPorItem * 1.8 : alturaPorItem;
            double alturaTotais = Mm(22);
            double alturaPagamentos = Mm(8) * Math.Max(1, venda.Pagamentos.Count);
            double alturaRodape = Mm(20);
            double altura = alturaCabecalho + alturaItens + alturaTotais + alturaPagamentos + alturaRodape + Mm(10);

            var doc = new PdfDocument();
            var pagina = doc.AddPage();
            pagina.Width = XUnit.FromPoint(largura);
            pagina.Height = XUnit.FromPoint(altura);

            using (var gfx = XGraphics.FromPdfPage(pagina))
            {
                double y = Mm(4);
                double xCentro = largura / 2;

                if (caminhoLogo != null && File.Exists(caminhoLogo))
                {
                    try
                    {
                        using (var imagem = XImage.FromFile(caminhoLogo))
                        {
                            double alturaImg = Mm(16);
                            double larguraImg = alturaImg * imagem.PixelWidth / imagem.PixelHeight;
                            gfx.DrawImage(imagem, xCentro - larguraImg / 2, y, larguraImg, alturaImg);
                            y += alturaImg + Mm(2);
                        }
                    }
                    catch { /* se a imagem falhar, segue sem logo */ }
                }

                y = CentralizarTexto(gfx, (loja?.NomeLoja ?? "AG3").ToUpperInvariant(), fonteTitulo, xCentro, y);
                y += Mm(1);
                if (!string.IsNullOrWhiteSpace(loja?.Endereco))
                    y = CentralizarTexto(gfx, loja.Endereco, fonteNormal, xCentro, y);
                if (!string.IsNullOrWhiteSpace(loja?.Telefone))
                    y = CentralizarTexto(gfx, loja.Telefone, fonteNormal, xCentro, y);
                if (!string.IsNullOrWhiteSpace(loja?.Cnpj))
                    y = CentralizarTexto(gfx, "CNPJ: " + loja.Cnpj, fonteNormal, xCentro, y);

                y += Mm(2);
                y = LinhaTracejada(gfx, margem, largura - margem, y);

                y = Texto(gfx, $"Venda nº {venda.NumeroVenda}", fonteNegrito, margem, y);
                y = Texto(gfx, $"{venda.DataHora:dd/MM/yyyy HH:mm}", fonteNormal, margem, y);
                if (!string.IsNullOrWhiteSpace(venda.ClienteNome))
                    y = Texto(gfx, $"Cliente: {venda.ClienteNome}", fonteNormal, margem, y);

                y += Mm(1.5);
                y = LinhaTracejada(gfx, margem, largura - margem, y);

                foreach (var item in venda.Itens)
                {
                    y = Texto(gfx, item.NomeProduto, fonteNegrito, margem, y, larguraUtil);
                    // Itens sem cadastro não têm código; mostra "s/ cód." no lugar.
                    string etiqueta = string.IsNullOrWhiteSpace(item.CodigoProduto) ? "s/ cód." : item.CodigoProduto;
                    string linhaQtd = $"{item.Quantidade} x {item.PrecoUnitario:0.00}   [{etiqueta}]";
                    string valorTotalItem = item.Subtotal.ToString("0.00");
                    DesenharLinhaValor(gfx, linhaQtd, valorTotalItem, fonteNormal, margem, largura - margem, y);
                    y += Mm(4.2);
                }

                y += Mm(1);
                y = LinhaTracejada(gfx, margem, largura - margem, y);

                DesenharLinhaValor(gfx, "TOTAL", $"R$ {venda.ValorTotal:0.00}", fonteGrande, margem, largura - margem, y);
                y += Mm(5.5);

                y = LinhaTracejada(gfx, margem, largura - margem, y);
                y = Texto(gfx, "Pagamento:", fonteNegrito, margem, y);
                foreach (var pagamento in venda.Pagamentos)
                {
                    DesenharLinhaValor(gfx, pagamento.FormaPagamento.Descricao(), $"R$ {pagamento.Valor:0.00}", fonteNormal, margem, largura - margem, y);
                    y += Mm(4);
                }

                y += Mm(2);
                y = LinhaTracejada(gfx, margem, largura - margem, y);
                y = CentralizarTexto(gfx, "Obrigado pela preferência!", fonteNormal, xCentro, y);
                y = CentralizarTexto(gfx, "Volte sempre.", fonteNormal, xCentro, y);
            }

            return doc;
        }

        private int MedirLinhasNome(string nome) => nome != null && nome.Length > 34 ? 2 : 1;

        private double Texto(XGraphics gfx, string texto, XFont fonte, double x, double y, double larguraMax = 0)
        {
            if (larguraMax > 0)
            {
                foreach (var linha in QuebrarLinha(gfx, texto, fonte, larguraMax))
                {
                    gfx.DrawString(linha, fonte, XBrushes.Black, new XPoint(x, y));
                    y += Mm(3.6);
                }
                return y;
            }
            gfx.DrawString(texto, fonte, XBrushes.Black, new XPoint(x, y));
            return y + Mm(3.6);
        }

        private double CentralizarTexto(XGraphics gfx, string texto, XFont fonte, double xCentro, double y)
        {
            var tamanho = gfx.MeasureString(texto, fonte);
            gfx.DrawString(texto, fonte, XBrushes.Black, new XPoint(xCentro - tamanho.Width / 2, y));
            return y + tamanho.Height * 0.85;
        }

        private double LinhaTracejada(XGraphics gfx, double x1, double x2, double y)
        {
            var caneta = new XPen(XColors.Black, 0.6) { DashStyle = XDashStyle.Dash };
            gfx.DrawLine(caneta, x1, y, x2, y);
            return y + Mm(2.5);
        }

        private void DesenharLinhaValor(XGraphics gfx, string esquerda, string direita, XFont fonte, double x1, double x2, double y)
        {
            gfx.DrawString(esquerda, fonte, XBrushes.Black, new XPoint(x1, y));
            var tamanho = gfx.MeasureString(direita, fonte);
            gfx.DrawString(direita, fonte, XBrushes.Black, new XPoint(x2 - tamanho.Width, y));
        }

        private System.Collections.Generic.List<string> QuebrarLinha(XGraphics gfx, string texto, XFont fonte, double larguraMax)
        {
            var linhas = new System.Collections.Generic.List<string>();
            var palavras = texto.Split(' ');
            string atual = "";
            foreach (var palavra in palavras)
            {
                var tentativa = string.IsNullOrEmpty(atual) ? palavra : atual + " " + palavra;
                if (gfx.MeasureString(tentativa, fonte).Width > larguraMax && !string.IsNullOrEmpty(atual))
                {
                    linhas.Add(atual);
                    atual = palavra;
                }
                else
                {
                    atual = tentativa;
                }
            }
            if (!string.IsNullOrEmpty(atual)) linhas.Add(atual);
            return linhas;
        }
    }
}
