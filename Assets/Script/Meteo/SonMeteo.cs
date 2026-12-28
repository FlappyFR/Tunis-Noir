using UnityEngine;

/// <summary>
/// Le son du temps, en couches (docs/METEO.md, partie 11) : l'air, le sol, et ce qui se trouve à moins de 10 m : tôle, bâche, eau. Sous un abri, les couches proches s'étouffent.
/// En voiture, les gouttes sur le toit ; sous un pont, le silence tombe d'un coup. Dans une maison, la pluie sur les vitres.
/// </summary>
[AddComponentMenu("")] // créé tout seul
[DefaultExecutionOrder(19)] // après SonHabitacle
public class SonMeteo : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    public static SonMeteo Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; Instance = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { Instance = new GameObject("Son de la météo").AddComponent<SonMeteo>(); DontDestroyOnLoad(Instance.gameObject); }

    public enum Couche { Air, Sol, Tole, Bache, Eau, Toit, Vitre, Grele, Vent, Sable, Cigales, Ruelle, Parapluie }
    private readonly AudioSource[] sources = new AudioSource[13];
    private readonly float[] niveaux = new float[13];
    private AudioLowPassFilter filtreAir;
    private float prochaineRecherche;
    private readonly Vector3[] places = new Vector3[3];
    private readonly float[] distances = new float[3];

    /// <summary>L'oreille est sous un abri ; à l'intérieur ; dans une voiture.</summary>
    public static bool Abrite { get; private set; }
    public static bool Interieur { get; private set; }
    public static bool EnVoiture { get; private set; }
    public float Volume(Couche c) => niveaux[(int)c];
    /// <summary>De 0 à 1 : le réglage du joueur.</summary>
    public static float Reglage => Mathf.Pow(Mathf.Clamp(OptionsDuJoueur.Actuelles.volumeMeteo, 0, 10) * 0.1f, 2f);

    private static AudioClip Fichier(Couche c)
    {
        var s = SonsDeMeteo.ParDefaut;
        return c switch { Couche.Ruelle => s.Sifflement, Couche.Parapluie => s.Pluie_bache, Couche.Air => s.Pluie_air, Couche.Sol => s.Pluie_sol, Couche.Tole => s.Pluie_tole, Couche.Bache => s.Pluie_bache, Couche.Eau => s.Pluie_eau, Couche.Toit => s.Pluie_toit, Couche.Vitre => s.Pluie_vitre, Couche.Grele => s.Grele, Couche.Vent => s.Vent_ville, Couche.Sable => s.Sable, _ => s.Cigales };
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var e = Meteo.Etat;
        bool rien = !Actif || !Meteo.Actif || (e.pluie < 0.1f && e.vent < 35f && e.poussiere < 0.05f && e.temperature < 34f && Precipitations.Grele < 0.01f);
        var oeil = OeilDuJoueur.Camera;
        if (rien || oeil == null) { for (int i = 0; i < sources.Length; i++) Regler((Couche)i, 0f, dt / 0.8f, Vector3.zero); return; }
        Vector3 o = oeil.transform.position;
        var j = JoueurDansLaRue.Lire();
        EnVoiture = j.existe && j.enVoiture;
        Vector3 tete = j.existe ? j.tete : o;
        if (Time.time >= prochaineRecherche) { prochaineRecherche = Time.time + 0.25f; Chercher(tete, EnVoiture ? j.vehicule : null); }
        bool avant = Abrite;
        Abrite = CarteAbri.Abrite(EnVoiture ? j.vehicule.position + Vector3.up * 1.6f : tete);

        float pluie = Mathf.Clamp01(Mathf.Sqrt(e.pluie / 60f)), proche = Abrite ? 0.30f : 1f;
        if (Interieur) proche = 0.06f;
        // Sous un parapluie, la pluie est sur la toile, juste au-dessus des oreilles
        bool toile = !Abrite && !EnVoiture && ParapluieDuJoueur.SousLaToile;
        if (toile) proche = 0.55f;
        float ouverte = EnVoiture ? Mathf.Lerp(0.16f, 0.8f, j.vitre) : 1f;
        float air = pluie * (Interieur ? 0.12f : Abrite ? 0.75f : toile ? 0.6f : 1f) * ouverte;
        // Sous un pont, le silence tombe d'un coup ; à pied, on glisse sous un porche
        float vite = EnVoiture ? dt / 0.06f : dt / 0.5f;
        Regler(Couche.Air, 0.75f * air, vite, o);
        Regler(Couche.Sol, 0.6f * pluie * proche * ouverte, vite, o);
        float gouttes = EtatMeteo.Passage(0.5f, 18f, e.pluie);
        Regler(Couche.Parapluie, toile ? 0.8f * gouttes : 0f, dt / 0.2f, o);
        if (sources[(int)Couche.Parapluie] != null) sources[(int)Couche.Parapluie].pitch = 1.22f;
        for (int i = 0; i < 3; i++) Regler(Couche.Tole + i, gouttes * (distances[i] < 10f ? 0.9f : 0f) * (Interieur ? 0.25f : 1f) * ouverte, dt / 0.5f, places[i]);
        Regler(Couche.Toit, EnVoiture && !Abrite ? 0.85f * Mathf.Clamp01(0.25f + 0.75f * pluie) * (pluie > 0f ? 1f : 0f) : 0f, dt / 0.06f, o);
        Regler(Couche.Vitre, Interieur && !EnVoiture ? 0.55f * pluie : 0f, dt / 0.5f, o);
        Regler(Couche.Grele, Precipitations.Grele * (Abrite ? 0.45f : 0.9f), dt / 0.4f, o);
        float vent = EtatMeteo.Passage(30f, 80f, e.vent) * (Interieur ? 0.2f : Abrite ? 0.6f : 1f) * ouverte;
        Regler(Couche.Vent, 0.8f * vent * VentDuMoment, dt / 0.6f, o);
        Regler(Couche.Ruelle, EnVoiture || Interieur ? 0f : 0.5f * EtatMeteo.Passage(40f, 85f, VentMeteo.Force) * ruelle, dt / 1.2f, o);
        Regler(Couche.Sable, 0.55f * e.poussiere * (Interieur ? 0.1f : 1f) * ouverte, dt / 0.6f, o);
        float jour = CielMeteo.Actif && JourEtNuit.Actif ? CielMeteo.Clarte : 1f;
        Regler(Couche.Cigales, 0.35f * EtatMeteo.Passage(34f, 38f, e.temperature) * EtatMeteo.Passage(0.4f, 0.8f, jour) * (1f - e.poussiere) * ouverte * (Interieur ? 0.3f : 1f), dt / 2f, o);
        if (sources[(int)Couche.Vent] != null) sources[(int)Couche.Vent].pitch = 0.85f + 0.3f * Mathf.Clamp01(e.vent / 90f) * VentDuMoment;
        if (filtreAir != null) filtreAir.cutoffFrequency = Mathf.MoveTowards(filtreAir.cutoffFrequency, Interieur ? 900f : EnVoiture ? Mathf.Lerp(1400f, 9000f, j.vitre) : Abrite ? 5500f : 20000f, 60000f * dt);
        if (avant != Abrite) Changements++;
    }
    /// <summary>Nombre de passages dehors/dessous (essais).</summary>
    public int Changements { get; private set; }

    /// <summary>Les rafales, de 0,6 à 1,3 (voir VentMeteo).</summary>
    public static float VentDuMoment { get; set; } = 1f;

    private void Chercher(Vector3 o, Transform laMienne)
    {
        for (int i = 0; i < 3; i++) distances[i] = 99f;
        foreach (var s in SurfacePluie.Toutes) Garder((int)s.genre, s.Point(o), o);
        if (Meteo.Etat.pluie > 0.5f)
        {
            foreach (var c in LectureConduite.Toutes) if (c != null && c.transform != laMienne) Garder(0, c.transform.position + Vector3.up * 1.4f, o);
            if (SolMouille.D.plein > 3f && CarteFlaques.Profondeur(new Vector3(o.x, o.y - 1.7f, o.z)) > 3f) Garder(2, o + Vector3.down * 1.6f, o);
        }
        // Dedans : un toit aussi à 2,5 m tout autour
        Interieur = DansUnePiece(o);
        ruelle = VentMeteo.Force > 40f ? Ruelle(o) : 0f;
    }
    private void Garder(int genre, Vector3 p, Vector3 o) { float d = Vector3.Distance(p, o); if (d < distances[genre] && !CarteAbri.Abrite(p + Vector3.up * 0.6f)) (distances[genre], places[genre]) = (d, p); }
    // Deux murs face à face, à moins de 5 m l'un de l'autre : le vent y siffle
    private float ruelle;
    private static float Ruelle(Vector3 o)
    {
        float mieux = 99f;
        for (int k = 0; k < 4; k++)
        {
            Vector3 d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
            if (Physics.Raycast(o, d, out var a, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Physics.Raycast(o, -d, out var b, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) mieux = Mathf.Min(mieux, a.distance + b.distance);
        }
        return 1f - EtatMeteo.Passage(3.5f, 5f, mieux);
    }
    /// <summary>Un toit au-dessus et tout autour, et des murs : une pièce.</summary>
    public static bool DansUnePiece(Vector3 o)
    {
        if (!CarteAbri.Abrite(o)) return false;
        for (int k = 0; k < 4; k++) if (!CarteAbri.Abrite(o + Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward * 2.5f)) return false;
        return Entoure(o);
    }
    // Des murs sur trois côtés : une pièce, pas un pont
    private static bool Entoure(Vector3 o) { int m = 0; for (int k = 0; k < 4; k++) if (Physics.Raycast(o, Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) m++; return m >= 3; }

    private void Regler(Couche c, float but, float pas, Vector3 place)
    {
        int i = (int)c;
        niveaux[i] = Mathf.MoveTowards(niveaux[i], but, pas);
        var s = sources[i];
        if (niveaux[i] <= 0.001f) { if (s != null && s.isPlaying) s.Stop(); return; }
        if (s == null)
        {
            var f = Fichier(c);
            if (f == null) return;
            bool posee = c is Couche.Tole or Couche.Bache or Couche.Eau;
            s = sources[i] = SonsDuJeu.Boucle(transform, Vector3.zero, f, 2.5f, 14f, "Météo, " + c, RangSon.Vent);
            if (!posee) s.spatialBlend = 0f;
            if (c == Couche.Air) filtreAir = s.gameObject.AddComponent<AudioLowPassFilter>();
        }
        if (s.spatialBlend > 0f) s.transform.position = place;
        s.volume = niveaux[i] * Reglage;
        if (!s.isPlaying) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); }
    }
}
