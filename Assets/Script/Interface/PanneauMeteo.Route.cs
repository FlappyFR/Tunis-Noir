using System.Text;

public partial class PanneauMeteo
{
    private readonly StringBuilder roues = new StringBuilder();
    private static int Abrites() { int n = 0; foreach (var a in PointAbri.Tous) n += a.Occupees; return n; }
    partial void Route()
    {
        Ajouter("Voiture", () =>
        {
            var j = JoueurDansLaRue.Lire();
            if (!j.existe || !j.enVoiture || !j.vehicule.TryGetComponent<EffetsMeteoConduite>(out var m) || !j.vehicule.TryGetComponent<LectureConduite>(out var c)) return "–";
            roues.Clear().Append($"{c.VitesseKmh:0} km/h, vent {m.PousseeVent:0.00} m/s²");
            for (int i = 0; i < c.NombreDeRoues; i++) roues.Append($"\n  roue {i + 1} : adhérence {m.AdherenceDe(i):0.00}, {m.ProfondeurDe(i):0.0} mm d'eau, flotte {m.FlottementDe(i):0.00}");
            return roues.ToString();
        });
        Ajouter("La rue", () => $"on voit × {SensMeteo.Vue:0.00}, on entend × {SensMeteo.Ouie:0.00}, {PassantMeteo.Occupes} passants surpris, {Abrites()} places prises sous les abris");
        Ajouter("Les autres", () => $"vitesse × {EffetsMeteoConduite.AllureDesGens:0.00}, distances × {EffetsMeteoConduite.EcartDesGens:0.0}");
    }
}
