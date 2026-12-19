using System;
using System.Collections.Generic;
using AG3.Core.Models;
using AG3.Data.Repositories;

namespace AG3.Data.Services
{
    public class ProdutoDuplicadoException : Exception
    {
        public ProdutoDuplicadoException(string tamanho, string cor)
            : base($"Já existe um produto cadastrado para este modelo com tamanho \"{tamanho}\"" +
                   (string.IsNullOrEmpty(cor) ? "" : $" e cor \"{cor}\"") + ".")
        {
        }
    }

    public class EstoqueService
    {
        private readonly ProdutoRepository _produtos = new ProdutoRepository();
        private readonly HierarquiaRepository _hierarquia = new HierarquiaRepository();

        public List<Marca> ListarMarcas() => _hierarquia.ListarMarcas();
        public Marca CriarMarca(string nome) => _hierarquia.CriarMarca(nome);
        public void RenomearMarca(int id, string novoNome) => _hierarquia.RenomearMarca(id, novoNome);
        public void ExcluirMarca(int id) => _hierarquia.ExcluirMarca(id);

        public List<Categoria> ListarCategorias(int marcaId) => _hierarquia.ListarCategorias(marcaId);
        public Categoria CriarCategoria(int marcaId, string nome) => _hierarquia.CriarCategoria(marcaId, nome);
        public void RenomearCategoria(int id, string novoNome) => _hierarquia.RenomearCategoria(id, novoNome);
        public void ExcluirCategoria(int id) => _hierarquia.ExcluirCategoria(id);

        public List<Modelo> ListarModelos(int categoriaId) => _hierarquia.ListarModelos(categoriaId);
        public Modelo CriarModelo(int categoriaId, string nome) => _hierarquia.CriarModelo(categoriaId, nome);
        public void RenomearModelo(int id, string novoNome) => _hierarquia.RenomearModelo(id, novoNome);
        public void ExcluirModelo(int id) => _hierarquia.ExcluirModelo(id);

        public List<Produto> Listar(string termoBusca = null, int? marcaId = null, int? categoriaId = null,
            int? modeloId = null, bool somenteAtivos = true, bool somenteEstoqueBaixo = false)
            => _produtos.Listar(termoBusca, marcaId, categoriaId, modeloId, somenteAtivos, somenteEstoqueBaixo);

        public List<Produto> ProdutosEstoqueBaixo() => _produtos.Listar(somenteEstoqueBaixo: true);

        public Produto ObterPorId(int id) => _produtos.ObterPorId(id);

        public Produto CadastrarProduto(Produto produto)
        {
            if (_produtos.ExisteTamanhoCor(produto.ModeloId, produto.Tamanho, produto.Cor))
                throw new ProdutoDuplicadoException(produto.Tamanho, produto.Cor);

            var codigoBase = _hierarquia.ObterCodigoHierarquia(produto.ModeloId);
            if (codigoBase == null)
                throw new InvalidOperationException("Modelo não encontrado.");

            // Código hierárquico: {marca}.{categoria}.{modelo}.{tamanho} — ex.: "1.2.3.38"
            string codigo = $"{codigoBase}.{produto.Tamanho}";

            return _produtos.Inserir(produto, codigo);
        }

        public void AtualizarProduto(Produto produto) => _produtos.Atualizar(produto);
    }
}
