using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Test.Models
{
    // Uporabnik: podatki Identity ter ime, priimek in status (US-01, US-04).
    public class ApplicationUser : IdentityUser
    {
        [Required]
        [StringLength(50)]
        public string Ime { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Priimek { get; set; } = string.Empty;

        // Deaktiviran uporabnik se ne more prijaviti (US-42).
        public bool Aktiven { get; set; } = true;

        public DateTime Ustvarjen { get; set; } = DateTime.UtcNow;

        public string PolnoIme => $"{Ime} {Priimek}".Trim();
    }
}
