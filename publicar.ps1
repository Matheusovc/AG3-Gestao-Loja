# Publica o AG3 (pasta pronta para copiar para o computador da loja, ou para gerar o Setup.exe).
# Uso: abra um PowerShell nesta pasta e rode:  .\publicar.ps1

$ErrorActionPreference = "Stop"
$raiz = $PSScriptRoot
$saida = Join-Path $raiz "dist\AG3"

Write-Host "Publicando AG3.App em $saida ..."
dotnet publish "$raiz\src\AG3.App\AG3.App.csproj" -c Release -o $saida --self-contained false

Write-Host ""
Write-Host "Pronto. Pasta publicada em: $saida"
Write-Host "Para instalar na loja: copie essa pasta inteira para o computador e rode AG3.exe."
Write-Host ""
Write-Host "Para gerar o instalador (Setup.exe), instale o Inno Setup e compile installer\AG3.iss"
Write-Host "(ou rode: & 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' installer\AG3.iss)"
