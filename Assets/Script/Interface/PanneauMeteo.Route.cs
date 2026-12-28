using System.Text;

public partial class PanneauMeteo
{
    private readonly StringBuilder roues = new StringBuilder();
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
        Ajouter("Les autres", () => $"vitesse × {EffetsMeteoConduite.AllureDesGens:0.00}, distances × {EffetsMeteoConduite.EcartDesGens:0.0}");
    }
}
