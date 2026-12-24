namespace AG3.Data
{
    internal static class Schema
    {
        public const string CriarTabelasSql = @"
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Marca (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Codigo INTEGER NOT NULL UNIQUE,
    Nome TEXT NOT NULL,
    Ativo INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Categoria (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    MarcaId INTEGER NOT NULL REFERENCES Marca(Id),
    Codigo INTEGER NOT NULL,
    Nome TEXT NOT NULL,
    Ativo INTEGER NOT NULL DEFAULT 1,
    UNIQUE(MarcaId, Codigo)
);

CREATE TABLE IF NOT EXISTS Modelo (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    CategoriaId INTEGER NOT NULL REFERENCES Categoria(Id),
    Codigo INTEGER NOT NULL,
    Nome TEXT NOT NULL,
    Ativo INTEGER NOT NULL DEFAULT 1,
    UNIQUE(CategoriaId, Codigo)
);

CREATE TABLE IF NOT EXISTS Produto (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ModeloId INTEGER NOT NULL REFERENCES Modelo(Id),
    Codigo TEXT NOT NULL UNIQUE,
    Tamanho TEXT NOT NULL,
    Cor TEXT,
    Nome TEXT NOT NULL,
    PrecoCusto NUMERIC NOT NULL DEFAULT 0,
    PrecoVenda NUMERIC NOT NULL DEFAULT 0,
    QuantidadeEstoque INTEGER NOT NULL DEFAULT 0,
    EstoqueMinimo INTEGER NOT NULL DEFAULT 2,
    Ativo INTEGER NOT NULL DEFAULT 1,
    CriadoEm TEXT NOT NULL,
    AtualizadoEm TEXT NOT NULL,
    UNIQUE(ModeloId, Tamanho, Cor)
);
CREATE INDEX IF NOT EXISTS IX_Produto_Nome ON Produto(Nome);

CREATE TABLE IF NOT EXISTS Venda (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    NumeroVenda INTEGER NOT NULL UNIQUE,
    DataHora TEXT NOT NULL,
    ClienteNome TEXT,
    ValorTotal NUMERIC NOT NULL,
    CustoTotal NUMERIC NOT NULL,
    Cancelada INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS IX_Venda_DataHora ON Venda(DataHora);

CREATE TABLE IF NOT EXISTS VendaItem (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    VendaId INTEGER NOT NULL REFERENCES Venda(Id),
    ProdutoId INTEGER NULL REFERENCES Produto(Id),
    CodigoProduto TEXT NOT NULL,
    NomeProduto TEXT NOT NULL,
    Quantidade INTEGER NOT NULL,
    PrecoUnitario NUMERIC NOT NULL,
    PrecoCustoUnitario NUMERIC NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_VendaItem_VendaId ON VendaItem(VendaId);

CREATE TABLE IF NOT EXISTS VendaPagamento (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    VendaId INTEGER NOT NULL REFERENCES Venda(Id),
    FormaPagamento TEXT NOT NULL,
    Valor NUMERIC NOT NULL,
    Parcelas INTEGER NOT NULL DEFAULT 1
);
CREATE INDEX IF NOT EXISTS IX_VendaPagamento_VendaId ON VendaPagamento(VendaId);

-- Auditoria: toda correção feita numa venda já registrada fica registrada aqui
-- (data/hora e o que mudou), preservando o histórico financeiro.
CREATE TABLE IF NOT EXISTS VendaEdicao (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    VendaId INTEGER NOT NULL REFERENCES Venda(Id),
    DataHora TEXT NOT NULL,
    Descricao TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_VendaEdicao_VendaId ON VendaEdicao(VendaId);

CREATE TABLE IF NOT EXISTS FechamentoCaixa (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Data TEXT NOT NULL UNIQUE,
    QuantidadeVendas INTEGER NOT NULL,
    TotalDinheiro NUMERIC NOT NULL,
    TotalPix NUMERIC NOT NULL,
    TotalDebito NUMERIC NOT NULL,
    TotalCredito NUMERIC NOT NULL,
    FaturamentoTotal NUMERIC NOT NULL,
    CustoTotal NUMERIC NOT NULL,
    LucroBruto NUMERIC NOT NULL,
    FechadoEm TEXT NOT NULL,
    Observacoes TEXT
);

CREATE TABLE IF NOT EXISTS Configuracao (
    Chave TEXT PRIMARY KEY,
    Valor TEXT
);
";
    }
}
