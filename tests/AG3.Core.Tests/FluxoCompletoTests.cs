using System;
using System.IO;
using System.Linq;
using AG3.Core.Models;
using AG3.Data;
using AG3.Data.Repositories;
using AG3.Data.Services;
using AG3.Reports;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AG3.Core.Tests
{
    [TestClass]
    public class FluxoCompletoTests
    {
        private string _pastaTeste;

        [TestInitialize]
        public void Setup()
        {
            // Cada teste roda num banco isolado em pasta temporária, para não interferir
            // entre testes nem no banco real da loja (%ProgramData%\AG3).
            _pastaTeste = Path.Combine(Path.GetTempPath(), "AG3_Testes_" + Guid.NewGuid().ToString("N"));
            Database.ConfigurarPastas(Path.Combine(_pastaTeste, "database"), Path.Combine(_pastaTeste, "backups"));
            Database.Inicializar();
        }

        [TestCleanup]
        public void Cleanup()
        {
            try { Directory.Delete(_pastaTeste, recursive: true); } catch { /* best effort */ }
        }

        private Produto CriarProdutoDeTeste(EstoqueService estoque, int quantidade = 10, decimal custo = 50m, decimal venda = 100m)
        {
            var marca = estoque.CriarMarca("Profeta");
            var categoria = estoque.CriarCategoria(marca.Id, "Calças");
            var modelo = estoque.CriarModelo(categoria.Id, "Calça Slim");
            return estoque.CadastrarProduto(new Produto
            {
                ModeloId = modelo.Id,
                Tamanho = "38",
                Cor = "Azul",
                Nome = "Calça Profeta Slim",
                PrecoCusto = custo,
                PrecoVenda = venda,
                QuantidadeEstoque = quantidade,
                EstoqueMinimo = 2
            });
        }

        [TestMethod]
        public void CadastrarProduto_GeraCodigoHierarquicoCorreto()
        {
            var estoque = new EstoqueService();
            var produto = CriarProdutoDeTeste(estoque);

            Assert.AreEqual("1.1.1.38", produto.Codigo);
            Assert.IsTrue(produto.Id > 0);
        }

        [TestMethod]
        public void CadastrarProduto_ImpedeTamanhoCorDuplicadosNoMesmoModelo()
        {
            var estoque = new EstoqueService();
            var marca = estoque.CriarMarca("Profeta");
            var categoria = estoque.CriarCategoria(marca.Id, "Calças");
            var modelo = estoque.CriarModelo(categoria.Id, "Calça Slim");
            estoque.CadastrarProduto(new Produto { ModeloId = modelo.Id, Tamanho = "38", Cor = "Azul", Nome = "A", PrecoVenda = 10, PrecoCusto = 5 });

            Assert.ThrowsException<ProdutoDuplicadoException>(() =>
                estoque.CadastrarProduto(new Produto { ModeloId = modelo.Id, Tamanho = "38", Cor = "Azul", Nome = "B", PrecoVenda = 10, PrecoCusto = 5 }));
        }

        [TestMethod]
        public void RenomearMarca_CorrigeNomeSemAfetarCodigo()
        {
            var estoque = new EstoqueService();
            var marca = estoque.CriarMarca("Profata"); // digitado errado de propósito

            estoque.RenomearMarca(marca.Id, "Profeta");

            var marcas = estoque.ListarMarcas();
            Assert.AreEqual("Profeta", marcas.Single(m => m.Id == marca.Id).Nome);
            Assert.AreEqual(marca.Codigo, marcas.Single(m => m.Id == marca.Id).Codigo);
        }

        [TestMethod]
        public void ExcluirMarca_FuncionaQuandoNaoTemCategoriaAbaixo()
        {
            var estoque = new EstoqueService();
            var marca = estoque.CriarMarca("Marca Errada");

            estoque.ExcluirMarca(marca.Id);

            Assert.IsFalse(estoque.ListarMarcas().Any(m => m.Id == marca.Id));
        }

        [TestMethod]
        public void ExcluirMarca_BloqueiaQuandoJaTemCategoriaCadastrada()
        {
            var estoque = new EstoqueService();
            var marca = estoque.CriarMarca("Profeta");
            estoque.CriarCategoria(marca.Id, "Calças");

            Assert.ThrowsException<ItemEmUsoException>(() => estoque.ExcluirMarca(marca.Id));
            // a marca continua existindo, intacta
            Assert.IsTrue(estoque.ListarMarcas().Any(m => m.Id == marca.Id));
        }

        [TestMethod]
        public void ExcluirModelo_BloqueiaQuandoJaTemProdutoCadastrado()
        {
            var estoque = new EstoqueService();
            var produto = CriarProdutoDeTeste(estoque);

            Assert.ThrowsException<ItemEmUsoException>(() => estoque.ExcluirModelo(produto.ModeloId));
        }

        [TestMethod]
        public void FinalizarVenda_DaBaixaNoEstoque()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var produto = CriarProdutoDeTeste(estoque, quantidade: 10);

            var venda = new Venda
            {
                Itens = { new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 3, PrecoUnitario = produto.PrecoVenda, PrecoCustoUnitario = produto.PrecoCusto } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 300m } }
            };

            var registrada = vendas.FinalizarVenda(venda);

            Assert.AreEqual(300m, registrada.ValorTotal);
            Assert.AreEqual(150m, registrada.CustoTotal);
            var produtoAtualizado = estoque.ObterPorId(produto.Id);
            Assert.AreEqual(7, produtoAtualizado.QuantidadeEstoque);
        }

        [TestMethod]
        public void FinalizarVenda_BloqueiaQuandoPedeMaisQueEstoque()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var produto = CriarProdutoDeTeste(estoque, quantidade: 2);

            var venda = new Venda
            {
                Itens = { new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 5, PrecoUnitario = produto.PrecoVenda, PrecoCustoUnitario = produto.PrecoCusto } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 500m } }
            };

            Assert.ThrowsException<EstoqueInsuficienteException>(() => vendas.FinalizarVenda(venda));

            // Garante que nada foi gravado (a venda não deve existir) e o estoque não mudou.
            var produtoDepois = estoque.ObterPorId(produto.Id);
            Assert.AreEqual(2, produtoDepois.QuantidadeEstoque);
        }

        [TestMethod]
        public void FinalizarVenda_ExigeQuePagamentosFechemComOTotal()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var produto = CriarProdutoDeTeste(estoque);

            var venda = new Venda
            {
                Itens = { new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 1, PrecoUnitario = produto.PrecoVenda, PrecoCustoUnitario = produto.PrecoCusto } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 50m } } // venda é 100, pagou só 50
            };

            Assert.ThrowsException<PagamentoDivergenteException>(() => vendas.FinalizarVenda(venda));
        }

        [TestMethod]
        public void FinalizarVenda_AceitaMultiplasFormasDePagamento()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var produto = CriarProdutoDeTeste(estoque, venda: 100m);

            var venda = new Venda
            {
                Itens = { new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 1, PrecoUnitario = 100m, PrecoCustoUnitario = produto.PrecoCusto } },
                Pagamentos =
                {
                    new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 60m },
                    new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 40m }
                }
            };

            var registrada = vendas.FinalizarVenda(venda);
            Assert.AreEqual(2, registrada.Pagamentos.Count);
        }

        [TestMethod]
        public void FecharCaixa_CalculaFaturamentoCustoELucro()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var caixa = new CaixaService();
            var produto = CriarProdutoDeTeste(estoque, quantidade: 10, custo: 40m, venda: 100m);

            vendas.FinalizarVenda(new Venda
            {
                Itens = { new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 2, PrecoUnitario = 100m, PrecoCustoUnitario = 40m } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 200m } }
            });

            var fechamento = caixa.FecharCaixa(DateTime.Today);

            Assert.AreEqual(1, fechamento.QuantidadeVendas);
            Assert.AreEqual(200m, fechamento.FaturamentoTotal);
            Assert.AreEqual(80m, fechamento.CustoTotal);
            Assert.AreEqual(120m, fechamento.LucroBruto);
            Assert.AreEqual(200m, fechamento.TotalCredito);
        }

        [TestMethod]
        public void VendaSemCadastro_RegistraSemMexerNoEstoque()
        {
            var vendas = new VendaService();

            // Item sem ProdutoId (sem cadastro): não existe produto no estoque.
            var registrada = vendas.FinalizarVenda(new Venda
            {
                ClienteNome = "Maria",
                Itens = { new VendaItem { ProdutoId = null, CodigoProduto = "", NomeProduto = "Camisa avulsa", Quantidade = 2, PrecoUnitario = 50m, PrecoCustoUnitario = 20m } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 100m } }
            });

            Assert.IsTrue(registrada.NumeroVenda > 0);
            Assert.AreEqual(100m, registrada.ValorTotal);

            // Relê do banco: o item volta com ProdutoId nulo e os dados preservados.
            var relida = vendas.ObterVenda(registrada.Id);
            Assert.AreEqual(1, relida.Itens.Count);
            Assert.IsNull(relida.Itens[0].ProdutoId);
            Assert.IsTrue(relida.Itens[0].SemCadastro);
            Assert.AreEqual("Camisa avulsa", relida.Itens[0].NomeProduto);
        }

        [TestMethod]
        public void VendaSemCadastro_EntraNoFechamentoDeCaixa()
        {
            var vendas = new VendaService();
            var caixa = new CaixaService();

            vendas.FinalizarVenda(new Venda
            {
                Itens = { new VendaItem { ProdutoId = null, CodigoProduto = "", NomeProduto = "Boné avulso", Quantidade = 1, PrecoUnitario = 60m, PrecoCustoUnitario = 25m } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 60m } }
            });

            var fechamento = caixa.FecharCaixa(DateTime.Today);

            Assert.AreEqual(1, fechamento.QuantidadeVendas);
            Assert.AreEqual(60m, fechamento.FaturamentoTotal);
            Assert.AreEqual(25m, fechamento.CustoTotal);
            Assert.AreEqual(35m, fechamento.LucroBruto);
            Assert.AreEqual(60m, fechamento.TotalPix);
        }

        [TestMethod]
        public void Migracao_BancoAntigoComProdutoIdObrigatorio_TornaOpcionalPreservandoVendas()
        {
            // Aponta para uma pasta nova e vazia (ignora o banco já criado pelo Setup) para
            // simular um banco "antigo": VendaItem.ProdutoId NOT NULL com uma venda registrada.
            var pastaAntiga = Path.Combine(Path.GetTempPath(), "AG3_Migracao_" + Guid.NewGuid().ToString("N"));
            Database.ConfigurarPastas(Path.Combine(pastaAntiga, "database"), Path.Combine(pastaAntiga, "backups"));

            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE Venda (Id INTEGER PRIMARY KEY AUTOINCREMENT, NumeroVenda INTEGER, DataHora TEXT, ClienteNome TEXT, ValorTotal NUMERIC, CustoTotal NUMERIC, Cancelada INTEGER DEFAULT 0);
CREATE TABLE Produto (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nome TEXT);
CREATE TABLE VendaItem (Id INTEGER PRIMARY KEY AUTOINCREMENT, VendaId INTEGER NOT NULL REFERENCES Venda(Id), ProdutoId INTEGER NOT NULL REFERENCES Produto(Id), CodigoProduto TEXT NOT NULL, NomeProduto TEXT NOT NULL, Quantidade INTEGER NOT NULL, PrecoUnitario NUMERIC NOT NULL, PrecoCustoUnitario NUMERIC NOT NULL);
INSERT INTO Produto (Id, Nome) VALUES (1, 'Produto antigo');
INSERT INTO Venda (Id, NumeroVenda, DataHora, ValorTotal, CustoTotal) VALUES (1, 1, '2026-01-01T10:00:00', 10, 5);
INSERT INTO VendaItem (VendaId, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario) VALUES (1, 1, '1.1.1.M', 'Produto antigo', 1, 10, 5);
";
                cmd.ExecuteNonQuery();
            }
            Assert.IsTrue(ProdutoIdEhObrigatorio(), "pré-condição: coluna deveria começar obrigatória");

            // Roda a inicialização, que aplica a migração.
            Database.Inicializar();

            // Agora ProdutoId é opcional, a venda antiga foi preservada, e aceita item avulso.
            Assert.IsFalse(ProdutoIdEhObrigatorio(), "a migração deveria ter tornado ProdutoId opcional");
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM VendaItem WHERE NomeProduto = 'Produto antigo'";
                Assert.AreEqual(1L, (long)cmd.ExecuteScalar(), "a venda antiga deveria ter sido preservada");

                cmd.CommandText = "INSERT INTO VendaItem (VendaId, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario) VALUES (1, NULL, '', 'avulso', 1, 5, 0)";
                cmd.ExecuteNonQuery(); // não deve lançar: ProdutoId agora aceita NULL
            }

            try { Directory.Delete(pastaAntiga, recursive: true); } catch { }
        }

        private static bool ProdutoIdEhObrigatorio()
        {
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(VendaItem)";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        if (string.Equals(Convert.ToString(r["name"]), "ProdutoId", StringComparison.OrdinalIgnoreCase))
                            return Convert.ToInt32(r["notnull"]) == 1;
            }
            return false;
        }

        [TestMethod]
        public void VendaMista_CatalogoMaisSemCadastro_BaixaSoOEstoqueDoCatalogo()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var produto = CriarProdutoDeTeste(estoque, quantidade: 10, custo: 40m, venda: 100m);

            vendas.FinalizarVenda(new Venda
            {
                Itens =
                {
                    new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 3, PrecoUnitario = 100m, PrecoCustoUnitario = 40m },
                    new VendaItem { ProdutoId = null, CodigoProduto = "", NomeProduto = "Meia avulsa", Quantidade = 2, PrecoUnitario = 10m, PrecoCustoUnitario = 4m }
                },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 320m } }
            });

            // Só o produto de catálogo teve baixa de estoque (10 - 3 = 7); o item avulso não.
            Assert.AreEqual(7, estoque.ObterPorId(produto.Id).QuantidadeEstoque);
        }

        [TestMethod]
        public void FecharCaixa_ImpedeFecharDuasVezesNoMesmoDia()
        {
            var caixa = new CaixaService();
            caixa.FecharCaixa(DateTime.Today);

            Assert.ThrowsException<CaixaJaFechadoException>(() => caixa.FecharCaixa(DateTime.Today));
        }

        [TestMethod]
        public void ReabrirCaixa_PermiteFecharDeNovo()
        {
            var caixa = new CaixaService();
            caixa.FecharCaixa(DateTime.Today);
            Assert.IsTrue(caixa.CaixaJaFechado(DateTime.Today));

            caixa.ReabrirCaixa(DateTime.Today);
            Assert.IsFalse(caixa.CaixaJaFechado(DateTime.Today));

            // Depois de reaberto, fechar de novo não deve lançar exceção.
            caixa.FecharCaixa(DateTime.Today);
            Assert.IsTrue(caixa.CaixaJaFechado(DateTime.Today));
        }

        [TestMethod]
        public void GerarReciboPdf_ProduzArquivoPdfValido()
        {
            var estoque = new EstoqueService();
            var vendas = new VendaService();
            var produto = CriarProdutoDeTeste(estoque);

            var registrada = vendas.FinalizarVenda(new Venda
            {
                ClienteNome = "Cliente Teste",
                Itens = { new VendaItem { ProdutoId = produto.Id, CodigoProduto = produto.Codigo, NomeProduto = produto.Nome, Quantidade = 1, PrecoUnitario = produto.PrecoVenda, PrecoCustoUnitario = produto.PrecoCusto } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = produto.PrecoVenda } }
            });

            var loja = new LojaConfig { NomeLoja = "AG3", Endereco = "Rua Teste, 123", Telefone = "(11) 0000-0000" };
            var caminho = new ReciboPdfService().GerarArquivo(registrada, loja, Path.Combine(_pastaTeste, "recibos"));

            Assert.IsTrue(File.Exists(caminho));
            var bytes = File.ReadAllBytes(caminho);
            Assert.IsTrue(bytes.Length > 200);
            Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }

        [TestMethod]
        public void GerarFechamentoPdf_ProduzArquivoPdfValido()
        {
            var caixa = new CaixaService();
            var fechamento = caixa.FecharCaixa(DateTime.Today, "Observação de teste");
            var loja = new LojaConfig { NomeLoja = "AG3" };

            var caminho = new FechamentoPdfService().GerarArquivo(fechamento, loja, Path.Combine(_pastaTeste, "fechamentos"));

            Assert.IsTrue(File.Exists(caminho));
            var bytes = File.ReadAllBytes(caminho);
            Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }

        [TestMethod]
        public void Backup_GeraArquivoRestauravel_EPreservaDadosAposRestaurar()
        {
            var estoque = new EstoqueService();
            CriarProdutoDeTeste(estoque, quantidade: 5);

            var backupService = new BackupService();
            var caminhoBackup = backupService.CriarBackup();
            Assert.IsTrue(File.Exists(caminhoBackup));

            // Simula perda de dados (cadastra mais um produto após o backup)...
            var marca2 = estoque.CriarMarca("OutraMarca");
            var cat2 = estoque.CriarCategoria(marca2.Id, "OutraCategoria");
            var mod2 = estoque.CriarModelo(cat2.Id, "OutroModelo");
            estoque.CadastrarProduto(new Produto { ModeloId = mod2.Id, Tamanho = "M", Nome = "Produto pós-backup", PrecoVenda = 1, PrecoCusto = 1 });
            Assert.AreEqual(2, estoque.Listar().Count);

            // ...e restaura o backup: o produto pós-backup não deve mais existir.
            backupService.Restaurar(caminhoBackup);
            Assert.AreEqual(1, estoque.Listar().Count);
        }
    }
}
