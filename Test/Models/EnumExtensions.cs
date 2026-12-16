using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Test.Models
{
    public static class EnumExtensions
    {
        // Ime iz [Display], sicer ime vrednosti.
        public static string PrikaznoIme(this Enum vrednost)
        {
            var ime = vrednost.ToString();
            var clan = vrednost.GetType().GetField(ime);
            var display = clan?.GetCustomAttribute<DisplayAttribute>();
            return display?.GetName() ?? ime;
        }
    }
}
