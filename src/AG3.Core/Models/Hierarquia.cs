using System;

namespace AG3.Core.Models
{
    public class Marca
    {
        public int Id { get; set; }
        public int Codigo { get; set; }
        public string Nome { get; set; }
        public bool Ativo { get; set; } = true;
    }

    public class Categoria
    {
        public int Id { get; set; }
        public int MarcaId { get; set; }
        public int Codigo { get; set; }
        public string Nome { get; set; }
        public bool Ativo { get; set; } = true;

        public string MarcaNome { get; set; }
    }

    public class Modelo
    {
        public int Id { get; set; }
        public int CategoriaId { get; set; }
        public int Codigo { get; set; }
        public string Nome { get; set; }
        public bool Ativo { get; set; } = true;

        public string CategoriaNome { get; set; }
        public string MarcaNome { get; set; }
    }
}
