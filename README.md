# AG3 — Sistema de Gestão (Estoque + Vendas + Caixa)

Aplicativo desktop para a loja de roupas masculinas AG3: cadastro de produtos com
código hierárquico (marca → categoria → modelo → tamanho), ponto de venda com baixa
automática de estoque, recibos em PDF (bobina térmica 80mm) e fechamento diário de
caixa com relatório em PDF. Feito para rodar bem num computador antigo (Windows 8.1,
4 GB de RAM): C# WinForms sobre .NET Framework 4.8 + SQLite local, sem dependência de
internet para o uso diário.

## Estrutura do projeto

```
AG3.sln
src/
  AG3.App/        WinForms (.exe) — telas e navegação
  AG3.Core/       Modelos de domínio
  AG3.Data/       Acesso a dados (SQLite), repositórios, serviços de negócio, backup
  AG3.Reports/    Geração de PDF (recibo e relatórios)
tests/
  AG3.Core.Tests/ Testes automatizados (cadastro, vendas, estoque, fechamento, PDF, backup)
installer/
  AG3.iss         Script do Inno Setup para gerar o Setup.exe
database/
  schema.sql      Cópia de referência do schema (o app cria isso sozinho)
docs/
  INSTALACAO.md
  BACKUP_RESTAURACAO.md
publicar.ps1      Script para gerar a pasta pronta para instalar (dotnet publish)
```

## Como abrir/rodar em desenvolvimento

Requer o .NET SDK 8 (ou mais novo) instalado nesta máquina de desenvolvimento — o app em
si roda em .NET Framework 4.8 na máquina da loja, mas o SDK 8 compila normalmente para
`net48` sem precisar de Visual Studio.

```powershell
dotnet build AG3.sln
dotnet test tests/AG3.Core.Tests/AG3.Core.Tests.csproj
dotnet run --project src/AG3.App/AG3.App.csproj
```

## Como publicar para instalar na loja

```powershell
.\publicar.ps1
```

Gera a pasta `dist/AG3` pronta para copiar para o computador da loja. Veja
`docs/INSTALACAO.md` para as instruções completas (incluindo como gerar um instalador
`Setup.exe` opcional) e `docs/BACKUP_RESTAURACAO.md` para backup/restauração dos dados.
