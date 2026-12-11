using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Test.Models
{
    /// <summary>
    /// Uporabnik aplikacije. Poleg podatkov, ki jih hrani ASP.NET Core Identity
    /// (e-pošta, geslo, telefon …), hranimo še ime in priimek (US-01, US-04).
    /// </summary>
    public class ApplicationUser : IdentityUser
    {
        [Required]
        [StringLength(50)]
        public string Ime { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Priimek { get; set; } = string.Empty;

        /// <summary>
        /// Deaktiviran uporabnik se ne more prijaviti (US-42).
        /// </summary>
        public bool Aktiven { get; set; } = true;

        public DateTime Ustvarjen { get; set; } = DateTime.UtcNow;

        public string PolnoIme => $"{Ime} {Priimek}".Trim();
    }
}
