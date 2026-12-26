using UnityEngine;

/// <summary>Panneau de test du conducteur et de la voiture (touche F3) : cible de chaque main et de chaque pied, siège, conduite lue...</summary>
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class PanneauVoiture : PanneauBase
{
    protected override string Touche => "f3";

    // Un bouton par geste, et un choc dans les quatre directions. À pied, ils ne font rien
    private void Boutons(CorpsConducteur corps)
    {
        void Geste(string nom, System.Action<GestesHabitacle> faire) => AjouterBouton(nom, () => { if (TryGetComponent(out GestesHabitacle g) && g.Possible) faire(g); });
        Geste("Ceinture", g => g.Ceinture());
        Geste("Radio", g => g.Radio());
        Geste("Station suivante", g => g.Station(1));
        Geste("Volume +", g => g.Volume(1));
        Geste("Clignotant gauche", g => g.Clignotant(-1));
        Geste("Clignotant droit", g => g.Clignotant(1));
        Geste("Détresse", g => g.Detresse());
        Geste("Phares", g => g.Phares());
        Geste("Essuie-glaces", g => g.EssuieGlaces());
        Geste("Toucher son front", g => g.ToucherLeFront());
        Geste("S'énerver", g => g.SEnerver());
        Geste("Protéger ses yeux", g => g.ProtegerLesYeux());
        void Choc(string nom, Vector3 elan) => AjouterBouton(nom, () => { if (corps.Assis && corps.Voiture.TryGetComponent(out ChocsVehicule c)) c.Simuler(elan * forceDuChoc, new Vector3(-elan.x * 0.85f, 0.6f, -elan.z * 2f)); });
        AjouterBouton("Force du choc : +2 m/s", () => forceDuChoc = forceDuChoc >= 14f ? 2f : forceDuChoc + 2f);
        Ajouter("Boutons de choc", () => $"{forceDuChoc:0} m/s");
        Choc("Choc de face", Vector3.back);
        Choc("Choc par l'arrière", Vector3.forward);
        Choc("Choc à gauche", Vector3.right);
        Choc("Choc à droite", Vector3.left);
    }
    private float forceDuChoc = 6f;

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
        Ajouter("Geste", () => !corps.Assis || !TryGetComponent(out GestesHabitacle g) ? "–" : $"gauche : {g.EnCours(0) ?? "aucun"} ({g.EnAttente(0)} en attente) ; droite : {g.EnCours(1) ?? (TryGetComponent(out ChangementVitesse b) && b.AuLevier ? "levier" : "aucun")} ({g.EnAttente(1)} en attente)");
        Ajouter("Dernier choc", () => !corps.Assis || !TryGetComponent(out ReactionChocs r) ? "–" : $"{r.DerniereForce:0.0} m/s, {r.DerniersDegats:0.0} points{(r.Inconscient ? ", inconscient" : r.Sonne ? ", sonné" : r.Suite != "" ? ", il " + r.Suite : "")}{(r.Crispe > 0.1f ? ", crispé" : "")}");
        if (Application.isEditor || Debug.isDebugBuild) Boutons(corps);
        if (Application.isEditor || Debug.isDebugBuild) AjouterInterrupteur("Vue de test (siège passager)", () => CamerasVehicule.VueDeTest, v => CamerasVehicule.VueDeTest = v);
    }
}
