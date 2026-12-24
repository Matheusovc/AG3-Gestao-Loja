using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AG3.Core.Models;
using AG3.Data;
using AG3.Data.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AG3.Core.Tests
{
    /// <summary>Testes da versão 1.1: edição de venda, crédito parcelado e migração segura.</summary>
    [TestClass]
    public class AtualizacaoV11Tests
    {
        private string _pasta;

        [TestInitialize]
        public void Setup()
        {
            _pasta = Path.Combine(Path.GetTempPath(), "AG3_V11_" + Guid.NewGuid().ToString("N"));
            Database.ConfigurarPastas(Path.Combine(_pasta, "database"), Path.Combine(_pasta, "backups"));
            Database.Inicializar();
        }

        [TestCleanup]
        public void Cleanup()
        {
            try { Directory.Delete(_pasta, recursive: true); } catch { }
        }

        private Produto NovoProduto(int estoque = 10, decimal preco = 100m, decimal custo = 40m, string tamanho = "M")
        {
            var e = new EstoqueService();
            var marca = e.ListarMarcas().FirstOrDefault() ?? e.CriarMarca("Profeta");
            var cat = e.ListarCategorias(marca.Id).FirstOrDefault() ?? e.CriarCategoria(marca.Id, "Camisas");
            var mod = e.ListarModelos(cat.Id).FirstOrDefault() ?? e.CriarModelo(cat.Id, "Básica");
            return e.CadastrarProduto(new Produto { ModeloId = mod.Id, Tamanho = tamanho, Nome = "Camisa Profeta " + tamanho, PrecoVenda = preco, PrecoCusto = custo, QuantidadeEstoque = estoque });
        }

        private Venda Vender(Produto p, int qtd, params VendaPagamento[] pagamentos) =>
            new VendaService().FinalizarVenda(new Venda
            {
                Itens = { new VendaItem { ProdutoId = p.Id, CodigoProduto = p.Codigo, NomeProduto = p.Nome, Quantidade = qtd, PrecoUnitario = p.PrecoVenda, PrecoCustoUnitario = p.PrecoCusto } },
                Pagamentos = pagamentos.ToList()
            });

        // ---------- Crédito parcelado ----------

        [TestMethod]
        public void CreditoParcelado_GravaELeParcelas()
        {
            var p = NovoProduto(preco: 300m);
            var v = Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 300m, Parcelas = 3 });

            var relida = new VendaService().ObterVenda(v.Id);
            Assert.AreEqual(3, relida.Pagamentos.Single().Parcelas);
            Assert.AreEqual("Cartão de Crédito 3x", relida.Pagamentos.Single().DescricaoCompleta);
            Assert.IsTrue(relida.Pagamentos.Single().CreditoParcelado);
        }

        [TestMethod]
        public void CreditoAVista_RegistraUmaParcela()
        {
            var p = NovoProduto();
            var v = Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 100m, Parcelas = 1 });
            var pag = new VendaService().ObterVenda(v.Id).Pagamentos.Single();
            Assert.AreEqual(1, pag.Parcelas);
            Assert.AreEqual("Cartão de Crédito à vista", pag.DescricaoCompleta);
        }

        [TestMethod]
        public void Parcelamento_SoPermitidoNoCredito_ENoLimite()
        {
            var p = NovoProduto();
            Assert.ThrowsException<ValidacaoVendaException>(() =>
                Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 100m, Parcelas = 2 }));
            Assert.ThrowsException<ValidacaoVendaException>(() =>
                Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 100m, Parcelas = 13 }));
            // Nenhuma das tentativas inválidas pode ter gravado venda nem baixado estoque.
            Assert.AreEqual(0, new VendaService().ListarDoDia(DateTime.Today).Count);
            Assert.AreEqual(10, new EstoqueService().ObterPorId(p.Id).QuantidadeEstoque);
        }

        [TestMethod]
        public void RelatorioFormasPagamento_SeparaCreditoAVistaEParcelado()
        {
            var p = NovoProduto(estoque: 10, preco: 100m);
            Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 100m, Parcelas = 1 });
            Vender(p, 2, new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 200m, Parcelas = 3 });
            Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 100m });

            var resumo = new CaixaService().ResumoPagamentos(DateTime.Today, DateTime.Today);
            Assert.AreEqual(100m, resumo.Single(r => r.Descricao == "Cartão de Crédito à vista").Total);
            Assert.AreEqual(200m, resumo.Single(r => r.Descricao == "Cartão de Crédito 3x").Total);
            Assert.AreEqual(100m, resumo.Single(r => r.Descricao == "Pix").Total);
            // O fechamento continua somando todo o crédito junto.
            Assert.AreEqual(300m, new CaixaService().ResumoDoDia(DateTime.Today).TotalCredito);
        }

        // ---------- Edição de venda ----------

        [TestMethod]
        public void EditarVenda_AlteraNomeEPreco_RecalculaTotal_EAuditaSemDuplicar()
        {
            var p = NovoProduto(estoque: 10, preco: 100m, custo: 40m);
            var outra = Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 100m });
            var v = Vender(p, 2, new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 200m });
            var itemId = v.Itens.Single().Id;

            var editada = new VendaService().EditarVenda(v.Id,
                new List<AlteracaoItemVenda> { new AlteracaoItemVenda { VendaItemId = itemId, NovoNome = "  Camisa corrigida  ", NovoPrecoUnitario = 90m } },
                new List<VendaPagamento> { new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 180m, Parcelas = 2 } });

            Assert.AreEqual("Camisa corrigida", editada.Itens.Single().NomeProduto, "nome deve ser salvo sem espaços extras");
            Assert.AreEqual(90m, editada.Itens.Single().PrecoUnitario);
            Assert.AreEqual(180m, editada.ValorTotal);
            Assert.AreEqual(80m, editada.CustoTotal, "custo não muda numa correção de nome/preço");
            Assert.AreEqual(1, editada.Itens.Count, "não pode duplicar itens");
            Assert.AreEqual(1, editada.Pagamentos.Count, "pagamentos antigos devem ser substituídos, não somados");
            Assert.AreEqual(2, editada.Pagamentos.Single().Parcelas);
            Assert.AreEqual(v.NumeroVenda, editada.NumeroVenda, "número da venda é preservado");

            var outraRelida = new VendaService().ObterVenda(outra.Id);
            Assert.AreEqual(100m, outraRelida.ValorTotal, "outra venda não pode ser afetada");
            Assert.AreEqual(p.Nome, outraRelida.Itens.Single().NomeProduto);

            Assert.AreEqual(7, new EstoqueService().ObterPorId(p.Id).QuantidadeEstoque, "edição não mexe no estoque (10 - 1 - 2)");

            var auditoria = new VendaService().ListarEdicoes(v.Id);
            Assert.AreEqual(1, auditoria.Count);
            StringAssert.Contains(auditoria[0].Descricao, "Camisa corrigida");
            StringAssert.Contains(auditoria[0].Descricao, "Total");
        }

        [TestMethod]
        public void EditarVenda_ReflexoEmCaixaERelatorios()
        {
            var p = NovoProduto(estoque: 10, preco: 100m, custo: 40m);
            var v = Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 100m });

            new VendaService().EditarVenda(v.Id,
                new List<AlteracaoItemVenda> { new AlteracaoItemVenda { VendaItemId = v.Itens.Single().Id, NovoNome = "Nome novo", NovoPrecoUnitario = 120m } },
                new List<VendaPagamento> { new VendaPagamento { FormaPagamento = FormaPagamento.Pix, Valor = 120m } });

            var caixa = new CaixaService();
            var dia = caixa.ResumoDoDia(DateTime.Today);
            Assert.AreEqual(120m, dia.FaturamentoTotal);
            Assert.AreEqual(120m, dia.TotalPix);
            Assert.AreEqual(80m, dia.LucroBruto);
            Assert.AreEqual(120m, caixa.ResumoPeriodo(DateTime.Today, DateTime.Today).FaturamentoTotal);
            Assert.AreEqual("Nome novo", caixa.TopProdutos(DateTime.Today, DateTime.Today).Single().Nome);
        }

        [TestMethod]
        public void EditarVenda_BloqueadaComCaixaFechado_LiberadaAoReabrir()
        {
            var p = NovoProduto();
            var v = Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 100m });
            var caixa = new CaixaService();
            caixa.FecharCaixa(DateTime.Today);

            var alteracao = new List<AlteracaoItemVenda> { new AlteracaoItemVenda { VendaItemId = v.Itens.Single().Id, NovoNome = "X", NovoPrecoUnitario = 50m } };
            var pag = new List<VendaPagamento> { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 50m } };

            Assert.ThrowsException<CaixaFechadoException>(() => new VendaService().EditarVenda(v.Id, alteracao, pag));
            Assert.AreEqual(100m, new VendaService().ObterVenda(v.Id).ValorTotal, "venda de caixa fechado não pode mudar");

            caixa.ReabrirCaixa(DateTime.Today);
            var editada = new VendaService().EditarVenda(v.Id, alteracao, pag);
            Assert.AreEqual(50m, editada.ValorTotal);
        }

        [TestMethod]
        public void EditarVenda_RejeitaDadosInvalidos_SemGravarNada()
        {
            var p = NovoProduto();
            var v = Vender(p, 1, new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 100m });
            var item = v.Itens.Single().Id;
            var svc = new VendaService();
            List<VendaPagamento> Pg(decimal valor) => new List<VendaPagamento> { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = valor } };
            List<AlteracaoItemVenda> Alt(string nome, decimal preco) => new List<AlteracaoItemVenda> { new AlteracaoItemVenda { VendaItemId = item, NovoNome = nome, NovoPrecoUnitario = preco } };

            Assert.ThrowsException<ValidacaoVendaException>(() => svc.EditarVenda(v.Id, Alt("   ", 100m), Pg(100m)), "nome vazio");
            Assert.ThrowsException<ValidacaoVendaException>(() => svc.EditarVenda(v.Id, Alt("Ok", 0m), Pg(0.01m)), "preço zero");
            Assert.ThrowsException<ValidacaoVendaException>(() => svc.EditarVenda(v.Id, Alt("Ok", -5m), Pg(100m)), "preço negativo");
            Assert.ThrowsException<PagamentoDivergenteException>(() => svc.EditarVenda(v.Id, Alt("Ok", 150m), Pg(100m)), "pagamento não fecha");
            Assert.ThrowsException<ValidacaoVendaException>(() => svc.EditarVenda(v.Id, Alt(p.Nome, 100m), Pg(100m)), "nada mudou");
            Assert.ThrowsException<ValidacaoVendaException>(() => svc.EditarVenda(v.Id,
                new List<AlteracaoItemVenda> { new AlteracaoItemVenda { VendaItemId = 999999, NovoNome = "x", NovoPrecoUnitario = 1m } }, Pg(100m)), "item de outra venda");

            var relida = svc.ObterVenda(v.Id);
            Assert.AreEqual(100m, relida.ValorTotal);
            Assert.AreEqual(p.Nome, relida.Itens.Single().NomeProduto);
            Assert.AreEqual(0, svc.ListarEdicoes(v.Id).Count, "tentativa inválida não gera auditoria");
        }

        [TestMethod]
        public void EditarVendaSemCadastro_Funciona()
        {
            var v = new VendaService().FinalizarVenda(new Venda
            {
                Itens = { new VendaItem { ProdutoId = null, CodigoProduto = "", NomeProduto = "Bone", Quantidade = 1, PrecoUnitario = 30m, PrecoCustoUnitario = 0 } },
                Pagamentos = { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 30m } }
            });
            var e = new VendaService().EditarVenda(v.Id,
                new List<AlteracaoItemVenda> { new AlteracaoItemVenda { VendaItemId = v.Itens.Single().Id, NovoNome = "Boné aba reta", NovoPrecoUnitario = 35m } },
                new List<VendaPagamento> { new VendaPagamento { FormaPagamento = FormaPagamento.Dinheiro, Valor = 35m } });
            Assert.AreEqual("Boné aba reta", e.Itens.Single().NomeProduto);
            Assert.IsNull(e.Itens.Single().ProdutoId);
        }

        // ---------- Persistência e migração ----------

        [TestMethod]
        public void Dados_PersistemAposReiniciarOPrograma()
        {
            var p = NovoProduto(estoque: 5);
            var v = Vender(p, 2, new VendaPagamento { FormaPagamento = FormaPagamento.CartaoCredito, Valor = 200m, Parcelas = 6 });

            // Simula fechar e abrir o programa: reconfigura o mesmo banco e inicializa de novo.
            Database.ConfigurarPastas(Path.Combine(_pasta, "database"), Path.Combine(_pasta, "backups"));
            Database.Inicializar();

            var relida = new VendaService().ObterVenda(v.Id);
            Assert.AreEqual(200m, relida.ValorTotal);
            Assert.AreEqual(6, relida.Pagamentos.Single().Parcelas);
            Assert.AreEqual(3, new EstoqueService().ObterPorId(p.Id).QuantidadeEstoque);
        }

        [TestMethod]
        public void BancoNovo_NaoGeraBackupDeAtualizacao()
        {
            Assert.AreEqual(0, Directory.GetFiles(Path.Combine(_pasta, "backups"), "pre_atualizacao_*.db").Length);
        }

        [TestMethod]
        public void Migracao_BancoDaVersao10_FazBackupAntes_EPreservaPagamentos()
        {
            // Simula exatamente o banco que está hoje na loja (v1.0): sem a coluna Parcelas
            // e sem a tabela de auditoria, com uma venda já registrada.
            var pastaProd = Path.Combine(Path.GetTempPath(), "AG3_ProdSim_" + Guid.NewGuid().ToString("N"));
            Database.ConfigurarPastas(Path.Combine(pastaProd, "database"), Path.Combine(pastaProd, "backups"));
            using (var conn = Database.AbrirConexao())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE Venda (Id INTEGER PRIMARY KEY AUTOINCREMENT, NumeroVenda INTEGER NOT NULL UNIQUE, DataHora TEXT NOT NULL, ClienteNome TEXT, ValorTotal NUMERIC NOT NULL, CustoTotal NUMERIC NOT NULL, Cancelada INTEGER NOT NULL DEFAULT 0);
CREATE TABLE Produto (Id INTEGER PRIMARY KEY AUTOINCREMENT, Nome TEXT);
CREATE TABLE VendaItem (Id INTEGER PRIMARY KEY AUTOINCREMENT, VendaId INTEGER NOT NULL REFERENCES Venda(Id), ProdutoId INTEGER NULL REFERENCES Produto(Id), CodigoProduto TEXT NOT NULL, NomeProduto TEXT NOT NULL, Quantidade INTEGER NOT NULL, PrecoUnitario NUMERIC NOT NULL, PrecoCustoUnitario NUMERIC NOT NULL);
CREATE TABLE VendaPagamento (Id INTEGER PRIMARY KEY AUTOINCREMENT, VendaId INTEGER NOT NULL REFERENCES Venda(Id), FormaPagamento TEXT NOT NULL, Valor NUMERIC NOT NULL);
INSERT INTO Venda (Id, NumeroVenda, DataHora, ValorTotal, CustoTotal) VALUES (1, 1, '2026-12-20T10:00:00', 250, 100);
INSERT INTO VendaItem (VendaId, ProdutoId, CodigoProduto, NomeProduto, Quantidade, PrecoUnitario, PrecoCustoUnitario) VALUES (1, NULL, '', 'Item antigo', 1, 250, 100);
INSERT INTO VendaPagamento (VendaId, FormaPagamento, Valor) VALUES (1, 'CartaoCredito', 250);
";
                cmd.ExecuteNonQuery();
            }

            Database.Inicializar();

            var backups = Directory.GetFiles(Path.Combine(pastaProd, "backups"), "pre_atualizacao_*.db");
            Assert.AreEqual(1, backups.Length, "deve existir exatamente um backup feito antes da migração");
            Assert.IsTrue(new FileInfo(backups[0]).Length > 0);

            var relida = new VendaService().ObterVenda(1);
            Assert.AreEqual(250m, relida.ValorTotal);
            Assert.AreEqual(1, relida.Pagamentos.Single().Parcelas, "pagamento antigo vira crédito à vista");
            Assert.AreEqual("Item antigo", relida.Itens.Single().NomeProduto);

            // Segunda abertura: nada pendente, então não pode gerar outro backup de atualização.
            Database.Inicializar();
            Assert.AreEqual(1, Directory.GetFiles(Path.Combine(pastaProd, "backups"), "pre_atualizacao_*.db").Length);

            try { Directory.Delete(pastaProd, recursive: true); } catch { }
        }
    }
}
