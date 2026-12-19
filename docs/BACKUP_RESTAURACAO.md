# AG3 — Backup e Restauração

## Onde ficam os dados

- Banco de dados: `C:\ProgramData\AG3\database\ag3.db`
- Backups: `C:\ProgramData\AG3\backups\`

Esses dois caminhos **não mudam** mesmo que o programa seja desinstalado, reinstalado ou
atualizado — os dados ficam sempre na mesma pasta, separados dos arquivos do programa.

## Backup automático

Toda vez que um backup é gerado (manual ou automático), ele cria um arquivo
`ag3_AAAAMMDD_HHMMSS.db` dentro de `C:\ProgramData\AG3\backups\`. Esse arquivo é uma
cópia completa e consistente do banco, gerada com o comando `VACUUM INTO` do SQLite —
ou seja, pode ser feita com o programa aberto, sem risco de gerar um backup corrompido.

Na tela **Configurações** do AG3 é possível:

- Definir uma **pasta extra de backup** (ex.: um pendrive) — toda vez que um backup for
  feito, uma cópia adicional vai para essa pasta também.
- Definir por **quantos dias manter** os backups antigos (o padrão é 30 dias; backups
  mais velhos que isso são apagados automaticamente ao clicar em "Fazer backup agora").

## Como fazer um backup manual

1. Abra o AG3 → **Configurações**.
2. Clique em **"Fazer backup agora"**.
3. O backup é salvo em `C:\ProgramData\AG3\backups\` (e também na pasta extra, se
   configurada). A lista de backups existentes aparece logo abaixo.

**Recomendação:** configure a pasta extra de backup para um pendrive e, de vez em
quando, leve esse pendrive para outro lugar (fora da loja). Isso protege contra perda
de dados em caso de o computador ser roubado, danificado ou ter o HD corrompido.

## Como restaurar um backup

1. Abra o AG3 → **Configurações**.
2. Clique em **"Restaurar de um arquivo..."**.
3. Escolha o arquivo `.db` do backup desejado (os backups ficam em
   `C:\ProgramData\AG3\backups\` por padrão).
4. Confirme — o AG3 avisa que isso vai substituir todos os dados atuais pelo conteúdo do
   backup escolhido.
5. **Antes de sobrescrever**, o próprio AG3 guarda automaticamente uma cópia de
   segurança do banco atual (prefixo `pre_restauracao_...`), então mesmo um engano na
   restauração pode ser desfeito.
6. Após restaurar, feche e abra o AG3 novamente.

## Em caso de perda total do computador

Se o computador for perdido/danificado, basta instalar o AG3 num computador novo (veja
`INSTALACAO.md`) e, na primeira execução, ir em Configurações → "Restaurar de um
arquivo..." apontando para o backup mais recente que você tiver guardado (pendrive,
nuvem pessoal, etc.). Todo o histórico de produtos, vendas e fechamentos volta.
