using UnityEngine;

/// <summary>Panneau de test du conducteur et de la voiture (touche F3) : cible de chaque main et de chaque pied, siège, conduite lue...</summary>
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class PanneauVoiture : PanneauBase
{
    protected override string Touche => "f3";

    protected override void Awake()
    {
        base.Awake();
        var corps = GetComponent<CorpsConducteur>();
        Ajouter("Voiture", () => !corps.Assis ? "à pied" : $"{corps.Voiture.name}, siège {corps.Siege * 100f:0} cm, dossier {corps.Dossier:0}°, volant sorti de {corps.Voiture.ProfondeurVolant * 100f:0} cm");
        string Main(int c) => $"{corps.Mains[c].Cible ?? "libre"}{(corps.Mains[c].Posee ? "" : $" ({corps.Mains[c].Avancement * 100f:0} %)")}{(corps.Mains[c].Manque > 0.005f ? $", manque {corps.Mains[c].Manque * 100f:0.0} cm" : "")}";
        Ajouter("Mains", () => corps.Assis ? $"gauche : {Main(0)} ; droite : {Main(1)}" : "–");
        Ajouter("Pieds", () => corps.Assis ? $"gauche : {corps.Pieds[0].Cible} ; droit : {corps.Pieds[1].Cible}" : "–");
        Ajouter("Volant", () => !corps.Assis || !TryGetComponent(out MainsVolant m) ? "–" : $"gauche {m.Cadran(0):0}° {m.Etat(0)}, droite {m.Cadran(1):0}° {m.Etat(1)}, {m.Reprises} reprises{(m.UneSeuleMain ? ", une seule main" : "")}");
        Ajouter("Corps", () => !corps.Assis || !TryGetComponent(out PoidsConducteur p) ? "–" : $"penché de {p.Penchement.z:0.0}° à droite, {p.Penchement.x:0.0}° en avant, bassin {p.Souleve * 100f:0.0} cm{(p.Ceinture ? ", ceinture" : "")}");
        Ajouter("Regard", () => !corps.Assis || !TryGetComponent(out RegardConducteur r) ? "–" : $"{r.Vise}, {corps.Regard.x:0}° à droite, {corps.Regard.y:0}° en haut{(r.HorsDeLaRoute > 0.05f ? $", hors de la route depuis {r.HorsDeLaRoute:0.0} s" : "")}");
        Ajouter("Conduite", () =>
        {
            if (!corps.Assis) return "–";
            var l = corps.Voiture.Conduite;
            return $"{l.VitesseKmh:0} km/h, rapport {(l.Rapport < 0 ? "R" : l.Rapport == 0 ? "0" : l.Rapport.ToString())}, {l.Regime:0} tr/min, avant {l.AccelerationAvant:0.0}, côté {l.AccelerationLaterale:0.0} m/s², volant {corps.Voiture.AngleVolant:0}°{(l.FreinAMain ? ", frein à main" : "")}";
        });
        if (Application.isEditor || Debug.isDebugBuild) AjouterInterrupteur("Vue de test (siège passager)", () => CamerasVehicule.VueDeTest, v => CamerasVehicule.VueDeTest = v);
    }
}
