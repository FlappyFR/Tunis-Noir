using UnityEngine;

/// <summary>
/// La caméra réagit à la conduite (docs/FLOU_DE_VITESSE.md, partie 5) : elle recule un peu quand la voiture pousse, se rapproche au freinage, élargit
/// l'image avec la vitesse et regarde vers la sortie des virages. Ne fait que donner des décalages à CarCamera, qui garde la main et la règle des murs.
/// Ajouté à la caméra par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(-10)] // avant CarCamera
[RequireComponent(typeof(CarCamera))]
[DisallowMultipleComponent]
public class CameraVitesse : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => Actif = true;

    /// <summary>Part gardée par le joueur, de 0 à 1.</summary>
    public static float Mouvements => ReglagesCamera.ParDefaut.mouvements * Mathf.Clamp01(OptionsDuJoueur.Actuelles.mouvements * 0.01f);

    /// <summary>Recul dû à l'accélération, en mètres (négatif : plus près).</summary>
    public float Ressort { get; private set; }

    private CarCamera voiture;
    private CarController derniere;
    private LectureConduite conduite;
    private float vitesseRessort, lacet, vLacet, roulis, vRoulis;

    private void Awake() => voiture = GetComponent<CarCamera>();
    private void OnDisable() => Annuler();

    private void Annuler()
    {
        Ressort = vitesseRessort = lacet = vLacet = roulis = vRoulis = 0f;
        voiture.ReculEnPlus = voiture.HauteurEnPlus = voiture.LacetEnPlus = voiture.Roulis = 0f;
        voiture.ChampEnPlus = null;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (voiture.Car != derniere) { derniere = voiture.Car; conduite = derniere != null ? derniere.GetComponent<LectureConduite>() : null; Annuler(); }
        if (!Actif || conduite == null || !voiture.enabled) { if (voiture.ChampEnPlus != null) Annuler(); return; }
        if (dt <= 0f) return;
        var r = ReglagesVitesse.ParDefaut;
        float part = Mouvements, v = conduite.VitesseKmh;

        // Ressort sans rebond : un coup de frein sec se sent tout de suite
        float but = Mathf.Clamp(conduite.AccelerationAvant * r.reculParAcceleration, r.limitesDuRecul.x, r.limitesDuRecul.y);
        float w = 5.8f / Mathf.Max(0.05f, r.tempsDuRessort), e = Mathf.Exp(-w * dt), y = Ressort - but, t = (vitesseRessort + w * y) * dt;
        vitesseRessort = (vitesseRessort - w * t) * e;
        Ressort = but + (y + t) * e;
        voiture.ReculEnPlus = (Ressort + r.reculParVitesse * ReglagesVitesse.Passage(30f, 130f, v)) * part;
        voiture.HauteurEnPlus = -r.baisse * ReglagesVitesse.Passage(50f, 130f, v) * part;
        voiture.ChampEnPlus = r.champ * ReglagesVitesse.Passage(30f, 130f, v) * part;

        // Vers la sortie du virage : là où la voiture sera dans un instant. Le joueur tourne la caméra : on lui laisse.
        float virage = conduite.AccelerationLaterale / Mathf.Max(4f, Mathf.Abs(conduite.Vitesse)) * Mathf.Rad2Deg * ReglagesVitesse.Passage(8f, 25f, v);
        bool libre = Time.time - voiture.DernierRegard > r.repriseDuRegard && !voiture.IsLookingBack && conduite.Vitesse > 0f;
        float regard = libre ? Mathf.Clamp(virage * 0.25f, -r.regardDansLeVirage, r.regardDansLeVirage) : 0f;
        lacet = Mathf.SmoothDamp(lacet, regard, ref vLacet, 0.35f, Mathf.Infinity, dt);
        roulis = Mathf.SmoothDamp(roulis, -Mathf.Clamp(conduite.AccelerationLaterale / 8f, -1f, 1f) * r.penchement, ref vRoulis, 0.3f, Mathf.Infinity, dt);
        voiture.LacetEnPlus = lacet * part;
        voiture.Roulis = (voiture.IsLookingBack ? -roulis : roulis) * part;
    }
}
