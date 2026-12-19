using Test.Models;

namespace Test.ViewModels
{
    // Podatki za tedenski koledar razpoložljivosti prostora (US-11).
    public class KoledarViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public required DateOnly ZacetniDan { get; init; }

        public required IReadOnlyList<DanKoledarja> Dnevi { get; init; }

        // Ali je mogoče iti na prejšnji teden (preteklih tednov ne prikazujemo).
        public bool ImaPrejsnjiTeden { get; init; }

        public DateOnly PrejsnjiTeden => ZacetniDan.AddDays(-Dnevi.Count);

        public DateOnly NaslednjiTeden => ZacetniDan.AddDays(Dnevi.Count);

        // Ure začetkov terminov (vrstice tabele) za vse dni skupaj, ker je urnik lahko po dnevih različen (US-22).
        public IReadOnlyList<TimeOnly> Ure =>
            Dnevi.SelectMany(d => d.Termini).Select(t => TimeOnly.FromDateTime(t.Zacetek)).Distinct().Order().ToList();

        // Termin dneva ob dani uri ali null, če je prostor takrat zaprt.
        public static Termin? TerminOb(DanKoledarja dan, TimeOnly ura) =>
            dan.Termini.FirstOrDefault(t => TimeOnly.FromDateTime(t.Zacetek) == ura);
    }
}
