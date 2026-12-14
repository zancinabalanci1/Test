namespace Test.Models
{
    public static class VrstaObvestilaExtensions
    {
        /// <summary>
        /// Bootstrap ikona za prikaz obvestila.
        /// </summary>
        public static string Ikona(this VrstaObvestila vrsta) => vrsta switch
        {
            VrstaObvestila.Oddana => "bi-send",
            VrstaObvestila.Potrjena => "bi-check-circle",
            VrstaObvestila.Zavrnjena => "bi-x-circle",
            VrstaObvestila.Preklicana => "bi-slash-circle",
            _ => "bi-alarm"
        };

        /// <summary>
        /// Bootstrap barva besedila ikone.
        /// </summary>
        public static string Barva(this VrstaObvestila vrsta) => vrsta switch
        {
            VrstaObvestila.Oddana => "text-primary",
            VrstaObvestila.Potrjena => "text-success",
            VrstaObvestila.Zavrnjena => "text-danger",
            VrstaObvestila.Preklicana => "text-secondary",
            _ => "text-warning"
        };
    }
}
