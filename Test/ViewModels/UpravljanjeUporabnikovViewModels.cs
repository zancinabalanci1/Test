namespace Test.ViewModels
{
    /// <summary>
    /// Ena vrstica v seznamu uporabnikov za administratorja (US-39).
    /// </summary>
    public record UporabnikVrstica(
        string Id,
        string PolnoIme,
        string Email,
        string Vloga,
        bool Aktiven,
        DateTime Ustvarjen);

    /// <summary>
    /// Seznam uporabnikov z iskanjem in filtri (US-39, US-42).
    /// </summary>
    public class UporabnikiSeznamViewModel
    {
        public string? Iskanje { get; set; }

        public string? Vloga { get; set; }

        /// <summary>
        /// null = vsi, true = samo aktivni, false = samo deaktivirani.
        /// </summary>
        public bool? Aktiven { get; set; }

        public IReadOnlyList<UporabnikVrstica> Uporabniki { get; set; } = [];

        public int SteviloAktivnih => Uporabniki.Count(u => u.Aktiven);

        public int SteviloDeaktiviranih => Uporabniki.Count(u => !u.Aktiven);
    }

    /// <summary>
    /// Podatki posameznega uporabnika za administratorja (US-03, US-39, US-42).
    /// </summary>
    public class UporabnikPodrobnostiViewModel
    {
        public string Id { get; set; } = string.Empty;

        public string Ime { get; set; } = string.Empty;

        public string Priimek { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string? Telefon { get; set; }

        public string Vloga { get; set; } = string.Empty;

        public bool Aktiven { get; set; }

        public DateTime Ustvarjen { get; set; }

        public int SteviloRezervacij { get; set; }

        public int PrihajajoceRezervacije { get; set; }

        /// <summary>
        /// Administrator ne more spreminjati vloge ali stanja lastnega računa.
        /// </summary>
        public bool JeTrenutniUporabnik { get; set; }

        public string PolnoIme => $"{Ime} {Priimek}".Trim();

        public string Zacetnice =>
            $"{(Ime.Length > 0 ? Ime[..1] : string.Empty)}{(Priimek.Length > 0 ? Priimek[..1] : string.Empty)}";
    }
}
