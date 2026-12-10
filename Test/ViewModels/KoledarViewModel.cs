using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Podatki za tedenski koledar razpoložljivosti prostora (US-11).
    /// </summary>
    public class KoledarViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public required DateOnly ZacetniDan { get; init; }

        public required IReadOnlyList<DanKoledarja> Dnevi { get; init; }

        /// <summary>
        /// Ali je mogoče iti na prejšnji teden (preteklih tednov ne prikazujemo).
        /// </summary>
        public bool ImaPrejsnjiTeden { get; init; }

        public DateOnly PrejsnjiTeden => ZacetniDan.AddDays(-Dnevi.Count);

        public DateOnly NaslednjiTeden => ZacetniDan.AddDays(Dnevi.Count);

        /// <summary>
        /// Ure začetkov terminov (vrstice tabele). Delovni čas je enak za vse dni.
        /// </summary>
        public IReadOnlyList<TimeOnly> Ure =>
            Dnevi[0].Termini.Select(t => TimeOnly.FromDateTime(t.Zacetek)).ToList();
    }
}
