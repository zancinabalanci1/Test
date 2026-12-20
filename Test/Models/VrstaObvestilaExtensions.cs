namespace Test.Models
{
    public static class VrstaObvestilaExtensions
    {
        // Bootstrap ikona za prikaz obvestila.
        public static string Ikona(this VrstaObvestila vrsta) => vrsta switch
        {
            VrstaObvestila.Oddana => "bi-send",
            VrstaObvestila.Potrjena => "bi-check-circle",
            VrstaObvestila.Zavrnjena => "bi-x-circle",
            VrstaObvestila.Preklicana => "bi-slash-circle",
            VrstaObvestila.TerminSproscen => "bi-bell",
            _ => "bi-alarm"
        };

        // Bootstrap barva besedila ikone.
        public static string Barva(this VrstaObvestila vrsta) => vrsta switch
        {
            VrstaObvestila.Oddana => "text-primary",
            VrstaObvestila.Potrjena => "text-success",
            VrstaObvestila.Zavrnjena => "text-danger",
            VrstaObvestila.Preklicana => "text-secondary",
            VrstaObvestila.TerminSproscen => "text-success",
            _ => "text-warning"
        };
    }
}
