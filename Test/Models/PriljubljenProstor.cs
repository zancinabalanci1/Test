namespace Test.Models
{
    // Prostor, ki ga je uporabnik shranil med priljubljene (US-09).
    public class PriljubljenProstor
    {
        public string UporabnikId { get; set; } = string.Empty;

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        public DateTime Dodano { get; set; }
    }
}
