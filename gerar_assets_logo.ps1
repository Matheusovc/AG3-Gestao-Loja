# Script utilitário (uso único): converte a logo original (fundo preto sólido) em um PNG
# com fundo transparente, e gera o ícone .ico da janela/app a partir dela.
# Uso: .\gerar_assets_logo.ps1

Add-Type -AssemblyName System.Drawing

$pastaAssets = Join-Path $PSScriptRoot "src\AG3.App\Assets"
$origem = Join-Path $PSScriptRoot "assets-fonte\logo_ag3_original.jpeg"
$destinoPng = Join-Path $pastaAssets "logo_ag3.png"
$destinoIco = Join-Path $pastaAssets "app.ico"

if (-not (Test-Path $origem)) {
    Write-Error "Arquivo de origem não encontrado: $origem"
    exit 1
}

# --- 1) Remove o fundo preto sólido (deixa transparente), via LockBits (rápido) ---
$bmpOriginal = [System.Drawing.Bitmap]::new($origem)
$bmp = [System.Drawing.Bitmap]::new($bmpOriginal.Width, $bmpOriginal.Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g0 = [System.Drawing.Graphics]::FromImage($bmp)
$g0.DrawImage($bmpOriginal, 0, 0, $bmpOriginal.Width, $bmpOriginal.Height)
$g0.Dispose()
$bmpOriginal.Dispose()

$rect = New-Object System.Drawing.Rectangle 0, 0, $bmp.Width, $bmp.Height
$dados = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadWrite, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$tamanhoBytes = [Math]::Abs($dados.Stride) * $bmp.Height
$buffer = New-Object byte[] $tamanhoBytes
[System.Runtime.InteropServices.Marshal]::Copy($dados.Scan0, $buffer, 0, $tamanhoBytes)

for ($i = 0; $i -lt $buffer.Length; $i += 4) {
    $b = $buffer[$i]; $gC = $buffer[$i + 1]; $r = $buffer[$i + 2]
    if ($r -lt 35 -and $gC -lt 35 -and $b -lt 35) {
        $buffer[$i + 3] = 0   # alpha = 0 (transparente)
    }
}

[System.Runtime.InteropServices.Marshal]::Copy($buffer, 0, $dados.Scan0, $tamanhoBytes)
$bmp.UnlockBits($dados)

# Reduz para um tamanho de exibição (sidebar/recibo nunca mostram a logo grande;
# mantém o arquivo leve, o que importa no computador de 4 GB de RAM da loja).
$larguraFinal = 480
$alturaFinal = [int]([Math]::Round($bmp.Height * ($larguraFinal / [double]$bmp.Width)))
$bmpFinal = New-Object System.Drawing.Bitmap $larguraFinal, $alturaFinal
$gFinal = [System.Drawing.Graphics]::FromImage($bmpFinal)
$gFinal.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$gFinal.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$gFinal.Clear([System.Drawing.Color]::Transparent)
$gFinal.DrawImage($bmp, 0, 0, $larguraFinal, $alturaFinal)
$gFinal.Dispose()
$bmpFinal.Save($destinoPng, [System.Drawing.Imaging.ImageFormat]::Png)
$bmpFinal.Dispose()
Write-Host "PNG com fundo transparente salvo em: $destinoPng"

# --- 2) Gera um .ico multi-resolução (16/32/48/256) com PNG embutido, a partir do PNG acima ---
function Resize-Bitmap($origem, $tamanho) {
    $destino = New-Object System.Drawing.Bitmap $tamanho, $tamanho
    $g = [System.Drawing.Graphics]::FromImage($destino)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($origem, 0, 0, $tamanho, $tamanho)
    $g.Dispose()
    return $destino
}

$tamanhos = @(16, 32, 48, 256)
$pngBytesPorTamanho = @{}
foreach ($t in $tamanhos) {
    $redimensionado = Resize-Bitmap $bmp $t
    $ms = New-Object System.IO.MemoryStream
    $redimensionado.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytesPorTamanho[$t] = $ms.ToArray()
    $redimensionado.Dispose()
    $ms.Dispose()
}
$bmp.Dispose()

$fs = [System.IO.File]::Open($destinoIco, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR
$bw.Write([UInt16]0)      # reserved
$bw.Write([UInt16]1)      # type = icon
$bw.Write([UInt16]$tamanhos.Count)

$offset = 6 + (16 * $tamanhos.Count)
foreach ($t in $tamanhos) {
    $bytes = $pngBytesPorTamanho[$t]
    $bw.Write([byte]($(if ($t -eq 256) { 0 } else { $t })))  # width (0 = 256)
    $bw.Write([byte]($(if ($t -eq 256) { 0 } else { $t })))  # height (0 = 256)
    $bw.Write([byte]0)    # color palette
    $bw.Write([byte]0)    # reserved
    $bw.Write([UInt16]1)  # color planes
    $bw.Write([UInt16]32) # bits per pixel
    $bw.Write([UInt32]$bytes.Length)
    $bw.Write([UInt32]$offset)
    $offset += $bytes.Length
}
foreach ($t in $tamanhos) {
    $bw.Write($pngBytesPorTamanho[$t])
}
$bw.Flush()
$fs.Close()

Write-Host "Ícone gerado em: $destinoIco"
