# AG3 — Instruções de Instalação

## O que você recebe

- `dist/AG3/` — pasta publicada do programa, pronta para copiar para o computador da loja
  (contém `AG3.exe` e os arquivos que ele precisa ao lado).
- `installer/AG3.iss` — script do Inno Setup para gerar um instalador `Setup.exe` com
  atalho no menu iniciar/área de trabalho (opcional, ver "Gerando o Setup.exe" abaixo).
- `database/schema.sql` — script de referência do banco de dados (o app já cria isso
  sozinho na primeira execução; este arquivo é só para consulta/documentação).

## Requisito: Microsoft .NET Framework 4.8

O computador da loja (Windows 8.1) precisa ter o **.NET Framework 4.8** instalado.
O Windows 8.1 já vem com uma versão mais antiga (4.5.1); para atualizar:

1. Baixe o instalador oficial da Microsoft: "Microsoft .NET Framework 4.8" (offline
   installer, ~115 MB) — pesquise por "download .NET Framework 4.8 offline installer"
   no site da Microsoft, ou use um link de atualização do Windows Update.
2. Rode o instalador no computador da loja (precisa de internet só nessa etapa, uma
   única vez) e reinicie se for pedido.
3. Depois disso, o AG3 funciona 100% offline.

Se o .NET 4.8 não estiver instalado, o próprio AG3 mostra um aviso explicando isso ao
abrir, em vez de travar sem explicação.

## Opção 1 — Instalação simples (pasta portátil)

1. Copie a pasta `dist/AG3` inteira para o computador da loja, por exemplo para
   `C:\AG3\`.
2. Dentro dela, crie um atalho de `AG3.exe` na Área de Trabalho (botão direito →
   Enviar para → Área de trabalho).
3. Pronto — é só abrir esse atalho para usar o sistema.

## Opção 2 — Instalador (Setup.exe)

Para gerar um instalador com atalhos automáticos e desinstalador:

1. Instale o [Inno Setup](https://jrsoftware.org/isinfo.php) (gratuito) nesta máquina de
   desenvolvimento.
2. Publique o app: rode `.\publicar.ps1` nesta pasta (ou `dotnet publish
   src/AG3.App/AG3.App.csproj -c Release -o dist/AG3 --self-contained false`).
3. Abra `installer/AG3.iss` no Inno Setup Compiler e clique em "Compile" (ou rode
   `ISCC.exe installer\AG3.iss` pela linha de comando).
4. O instalador final aparece em `dist/Setup.exe`. Copie esse único arquivo para o
   computador da loja e rode-o (pede permissão de administrador).

**Importante:** o desinstalador gerado pelo Inno Setup remove apenas os arquivos do
programa — ele nunca apaga a pasta de dados (`%ProgramData%\AG3`), então desinstalar e
reinstalar o AG3 não apaga o histórico de vendas/estoque.

## Onde ficam os dados

O banco de dados fica em `C:\ProgramData\AG3\database\ag3.db`, e os backups em
`C:\ProgramData\AG3\backups\`, **independente de onde o programa foi instalado**. Veja
`BACKUP_RESTAURACAO.md` para os detalhes de backup e restauração.
