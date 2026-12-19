namespace AG3.Core.Models
{
    public class LojaConfig
    {
        public string NomeLoja { get; set; } = "AG3";
        public string Endereco { get; set; } = "";
        public string Telefone { get; set; } = "";
        public string Cnpj { get; set; } = "";
        public int EstoqueMinimoPadrao { get; set; } = 2;
        public string PastaBackup { get; set; } = "";
        public int DiasManterBackup { get; set; } = 30;
    }
}
