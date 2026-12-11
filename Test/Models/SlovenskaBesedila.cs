namespace Test.Models
{
    /// <summary>
    /// Pomožne funkcije za slovnično pravilne izpise (ednina, dvojina, množina).
    /// </summary>
    public static class SlovenskaBesedila
    {
        /// <summary>
        /// Vrne število ur s pravilno obliko: 1 ura, 2 uri, 3 ure, 5 ur, 101 ura ...
        /// </summary>
        public static string Ure(int stevilo) => (Math.Abs(stevilo) % 100) switch
        {
            1 => $"{stevilo} ura",
            2 => $"{stevilo} uri",
            3 or 4 => $"{stevilo} ure",
            _ => $"{stevilo} ur"
        };
    }
}
