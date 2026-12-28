using UnityEngine;

/// <summary>
/// La buée sur les vitres d'une voiture (docs/METEO.md, partie 6) : sous 15°, vitres fermées, elle part des bords et avance. Le conducteur l'essuie de la main, puis met la ventilation ; les balais n'y font rien.
/// Au-dessus de 0,5, on ne reconnaît plus personne à l'intérieur. Ajouté à toutes les voitures par EnterableVehicle ; ne coûte rien par temps doux.
/// </summary>
[DefaultExecutionOrder(158)] // après PareBriseMouille
[DisallowMultipleComponent]
public class Buee : MonoBehaviour
{
    // ------------------------------------------------------------------
    // Les calculs, sans Unity
    // ------------------------------------------------------------------

    public const float TemperatureMaximum = 15f, SeuilEssuyer = 0.5f, SeuilCache = 0.5f, GeneDUnTemoin = 20f, TraceRembuee = 45f;
    /// <summary>Ce qui se dépose par minute réelle. Seul et sec : 0,1 ; seul et trempé : 0,35.</summary>
    public static float Montee(int personnes, float mouille) => personnes <= 0 ? 0f : 0.10f * personnes + 0.25f * Mathf.Clamp01(mouille);
    /// <summary>Changement par minute. ouverte : la vitre la plus baissée, de 0 à 1.</summary>
    public static float ParMinute(float temperature, int personnes, float mouille, float ouverte, bool ventilation)
    {
        float part = -Mathf.Clamp01(ouverte / 0.5f);           // à moitié ouverte : -1
        if (ventilation) part = Mathf.Min(part, -0.5f);
        if (part < -0.02f) return part;
        return temperature < TemperatureMaximum && personnes > 0 ? Montee(personnes, mouille) : -0.2f; // plus personne, ou il fait doux
    }

    // ------------------------------------------------------------------

    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { Actif = true; matiere = null; }
    internal static Material Matiere => matiere != null ? matiere : matiere = new Material(Resources.Load<Shader>("Meteo/Buee")) { hideFlags = HideFlags.HideAndDontSave };
    private static Material matiere;

    /// <summary>De 0 (claires) à 1 (couvertes).</summary>
    public float Valeur { get; set; }
    public bool Ventilation { get; set; }
    /// <summary>Des gens assis que le jeu ne compte pas tout seul : quelqu'un qui attend dans une voiture garée.</summary>
    public int Autres { get; set; }
    public int Personnes { get; private set; }
    /// <summary>On ne voit plus qui est dedans.</summary>
    public bool Cache => Valeur > SeuilCache;
    /// <summary>Quelqu'un attend dans cette voiture arrêtée : ses vitres le trahissent.</summary>
    public bool TrahitQuelquUn => Personnes > 0 && Valeur > 0.3f && (conduite == null || conduite.VitesseKmh < 1f);
    /// <summary>La gêne de plus pour un témoin qui regarde ce personnage : 20 derrière des vitres embuées.</summary>
    public static float GeneDe(GameObject personne) =>
        personne != null && personne.TryGetComponent<PlayerVehicleInteraction>(out var p) && p.CurrentVehicle != null && p.CurrentVehicle.TryGetComponent<Buee>(out var b) && b.Cache ? GeneDUnTemoin : 0f;

    private Habitacle h;
    private LectureConduite conduite;
    private EquipementVoiture equipement;
    private VehicleGlassDamage verres;
    private TrafficCar circulation;
    private Mouille conducteur;
    private float prochain, ouverte;

    private void Start() { TryGetComponent(out h); TryGetComponent(out conduite); TryGetComponent(out equipement); TryGetComponent(out verres); TryGetComponent(out circulation); prochain = Time.time + (GetEntityId().GetHashCode() & 15) * 0.03f; }

    private void Update()
    {
        if (!Actif || !Meteo.Actif) { if (Valeur > 0f) { Valeur = 0f; Oublier(); Afficher(); } if (conducteur != null) { conducteur.SansAir = false; conducteur = null; } return; }
        float froid = Meteo.Etat.temperature;
        if (Valeur <= 0f && froid >= TemperatureMaximum) { if (conducteur != null) { conducteur.SansAir = false; conducteur = null; } return; }
        if (Time.time >= prochain) { prochain = Time.time + 0.5f; Regarder(froid); }
        float avant = Valeur;
        Valeur = Mathf.Clamp01(Valeur + ParMinute(froid, Personnes, conducteur != null ? conducteur.Valeur : 0f, ouverte, Ventilation) * Time.deltaTime / 60f);
        if (vitres != null) Rembuer(avant);
        Afficher();
    }

    // Qui est là, et ce qui est ouvert
    private void Regarder(float froid)
    {
        int n = Autres;
        var j = JoueurDansLaRue.Lire();
        bool joueur = j.existe && j.enVoiture && j.vehicule == transform;
        var mouille = joueur ? j.racine.GetComponent<Mouille>() : null;
        if (conducteur != null && conducteur != mouille) conducteur.SansAir = false;
        conducteur = mouille;
        if (joueur) n++; else if (circulation != null && circulation.isActiveAndEnabled) n++;
        if (h != null && PassagerVoiture.De(h) is { Assis: true }) n++;
        Personnes = n;
        ouverte = 0f;
        if (equipement != null) ouverte = Mathf.Max(equipement.VitreOuverte(-1), equipement.VitreOuverte(1));
        if (verres != null) foreach (var nom in Noms) if (verres.GetState(nom) == VehicleGlassState.Broken) ouverte = 1f;
        if (h != null) for (int c = -1; c <= 1; c += 2) if (h.Valeur(c < 0 ? PieceVehicule.PortiereGauche : PieceVehicule.PortiereDroite) > 5f) ouverte = 1f;
        if (Ventilation && conduite != null && !conduite.MoteurAllume) Ventilation = false;
        // Les autres conducteurs ne laissent pas monter la buée
        if (!joueur && circulation != null && Valeur > SeuilEssuyer && (conduite == null || conduite.MoteurAllume)) Ventilation = true;
        if (conducteur != null) conducteur.SansAir = froid < TemperatureMaximum && ouverte < 0.05f;
    }

    // ------------------------------------------------------------------
    // Les vitres
    // ------------------------------------------------------------------

    private static readonly string[] Noms = { "Glass_Windshield", "Glass_Rear", "Glass_Door_L", "Glass_Door_R", "Glass_Quarter_L", "Glass_Quarter_R" };
    public enum Place { PareBrise, Arriere, Gauche, Droite, CustodeGauche, CustodeDroite }
    private const int MaximumDePoints = 32;

    private class Vitre
    {
        public MeshFilter source, copie;
        public Renderer original;
        public MeshRenderer rendu;
        public MaterialPropertyBlock bloc;
        public Matrix4x4 versPlan;      // de la voiture au repos à la vitre : x le long, y vers le haut, en mètres
        public Vector2 milieu, demi;
        public Vector3[] points;        // la vitre, dans le repère de la voiture
        // Ce qu'une main ou un doigt y a tracé : place, demi-largeur, 1 = relié au suivant
        public readonly Vector4[] trace = new Vector4[MaximumDePoints];
        public int nombre, souvenirs;
        public float clair;
    }
    private Vitre[] vitres;

    private void Preparer()
    {
        vitres = new Vitre[Noms.Length];
        for (int i = 0; i < Noms.Length; i++)
        {
            var t = VehicleDamageManager.FindDeep(transform, Noms[i]);
            var f = t != null ? t.GetComponentInChildren<MeshFilter>() : null;
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable || !f.TryGetComponent<Renderer>(out var r)) continue;
            // La buée ne monte que vitres et portières fermées : elles sont à leur place
            Matrix4x4 voiture = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var v = new Vitre { source = f, original = r, points = System.Array.ConvertAll(f.sharedMesh.vertices, p => voiture.MultiplyPoint3x4(p)) };
            Vector3 long_ = i < 2 ? Vector3.right : Vector3.forward;
            float min = float.MaxValue, max = float.MinValue; foreach (var p in v.points) { float x = Vector3.Dot(p, long_); min = Mathf.Min(min, x); max = Mathf.Max(max, x); }
            float centre = (min + max) * 0.5f, large = Mathf.Max(0.05f, (max - min) * 0.2f), yb = 99f, yh = -99f; Vector3 bas = Vector3.zero, haut = Vector3.up;
            foreach (var p in v.points) { if (Mathf.Abs(Vector3.Dot(p, long_) - centre) > large) continue; if (p.y < yb) (yb, bas) = (p.y, p); if (p.y > yh) (yh, haut) = (p.y, p); }
            Vector3 monte = haut - bas; monte = (monte - long_ * Vector3.Dot(monte, long_)).normalized;
            v.versPlan = Matrix4x4.TRS(bas, Quaternion.LookRotation(Vector3.Cross(long_, monte), monte), Vector3.one).inverse;
            Vector2 a = Vector2.one * 99f, b = -a; foreach (var p in v.points) { Vector2 q = v.versPlan.MultiplyPoint3x4(p); a = Vector2.Min(a, q); b = Vector2.Max(b, q); }
            (v.milieu, v.demi) = ((a + b) * 0.5f, (b - a) * 0.5f);
            v.bloc = new MaterialPropertyBlock();
            v.bloc.SetMatrix(PlanId, v.versPlan * voiture);
            v.bloc.SetVector(BordsId, new Vector4(v.milieu.x, v.milieu.y, v.demi.x, v.demi.y));
            // De quel côté du plan est l'extérieur
            v.bloc.SetFloat(DehorsId, i is 0 or 2 or 4 ? 1f : -1f);
            vitres[i] = v;
        }
    }

    private static readonly int PlanId = Shader.PropertyToID("_VersPlan"), BordsId = Shader.PropertyToID("_Bords"), DehorsId = Shader.PropertyToID("_Dehors"), BueeId = Shader.PropertyToID("_Buee"), TraceId = Shader.PropertyToID("_Trace"), ClairId = Shader.PropertyToID("_Clair");

    private void Afficher()
    {
        bool oui = Actif && Valeur > 0.004f && OeilDuJoueur.Pres(transform.position, 30f);
        if (vitres == null) { if (!oui) return; Preparer(); }
        for (int i = 0; i < vitres.Length; i++)
        {
            var v = vitres[i];
            if (v == null) continue;
            bool celle = oui && v.original != null && v.original.enabled && (verres == null || verres.GetState(Noms[i]) != VehicleGlassState.Broken);
            if (v.rendu == null) { if (!celle) continue; Poser(v); }
            if (v.rendu.enabled != celle) v.rendu.enabled = celle;
            if (!celle) continue;
            if (v.copie.sharedMesh != v.source.sharedMesh) v.copie.sharedMesh = v.source.sharedMesh;
            v.bloc.SetFloat(BueeId, Valeur); v.bloc.SetFloat(ClairId, v.nombre > 1 ? v.clair : 0f); v.bloc.SetVectorArray(TraceId, v.trace);
            v.rendu.SetPropertyBlock(v.bloc);
        }
    }

    private static void Poser(Vitre v)
    {
        var o = new GameObject("Buée") { layer = v.source.gameObject.layer };
        o.transform.SetParent(v.source.transform, false);
        v.copie = o.AddComponent<MeshFilter>();
        v.rendu = o.AddComponent<MeshRenderer>();
        v.rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        v.rendu.sharedMaterial = Matiere;
    }

    // ------------------------------------------------------------------
    // La main et le doigt
    // ------------------------------------------------------------------

    private Vitre La(Place p) { if (vitres == null) Preparer(); return vitres[(int)p]; }
    /// <summary>Où en est la trace laissée sur cette vitre : 1 = toute fraîche, 0 = rembuée ou aucune.</summary>
    public float Trace(Place p) { var v = La(p); return v != null && v.nombre > 1 ? v.clair : 0f; }
    public int PointsTraces(Place p) => La(p)?.nombre ?? 0;

    /// <summary>Un point de cette vitre, dans le repère de la voiture au repos. u et v : de -1 à 1 depuis le milieu ; metres : décalage le long et vers le haut.</summary>
    public bool Point(Place place, float u, float v, Vector2 metres, out Vector3 point, out Vector3 dehors)
    {
        point = dehors = default;
        var x = La(place);
        if (x == null) return false;
        Vector2 q = x.milieu + Vector2.Scale(x.demi, new Vector2(u, v)) + metres;
        // Elle est bombée : la profondeur des points voisins
        float s = 0f, z = 0f;
        foreach (var p in x.points) { Vector3 l = x.versPlan.MultiplyPoint3x4(p); float d = ((Vector2)l - q).sqrMagnitude; if (d > 0.09f) continue; float w = 1f / (d * d + 1e-6f); s += w; z += w * l.z; }
        var inverse = x.versPlan.inverse;
        point = inverse.MultiplyPoint3x4(new Vector3(q.x, q.y, s > 0f ? z / s : 0f));
        dehors = inverse.MultiplyVector(Vector3.forward).normalized * (place is Place.PareBrise or Place.Gauche or Place.CustodeGauche ? 1f : -1f);
        return true;
    }

    /// <summary>Commence une trace sur cette vitre. souvenir : elle réapparaîtra à la buée suivante (le gras du doigt).</summary>
    public void Commencer(Place place, bool souvenir = false) { var v = La(place); if (v == null) return; System.Array.Clear(v.trace, 0, MaximumDePoints); v.nombre = 0; v.clair = 1f; v.souvenirs = souvenir ? 1 : 0; }

    /// <summary>La main passe ici (repère de la voiture). leve : le doigt vient de se poser, rien ne relie ce point au précédent. pas : écart entre deux points, en demi-largeurs.</summary>
    public void Toucher(Place place, Vector3 point, float demiLargeur, bool leve = false, float pas = 0.45f)
    {
        var v = La(place);
        if (v == null || v.nombre >= MaximumDePoints) return;
        Vector2 q = v.versPlan.MultiplyPoint3x4(point);
        if (v.nombre > 0 && !leve && ((Vector2)v.trace[v.nombre - 1] - q).magnitude < demiLargeur * pas) return;
        if (v.nombre > 0) v.trace[v.nombre - 1].w = leve ? 0f : 1f;
        v.trace[v.nombre++] = new Vector4(q.x, q.y, demiLargeur, 0f);
        v.clair = 1f;
    }

    private void Rembuer(float avant)
    {
        foreach (var v in vitres)
        {
            if (v == null || v.nombre == 0) continue;
            if (v.clair > 0f) v.clair = Mathf.Max(0f, v.clair - Time.deltaTime / TraceRembuee);
            // Tout était parti, et ça revient : le dessin d'avant se voit encore une fois
            if (v.souvenirs == 1 && Valeur < 0.05f) { v.souvenirs = 2; v.clair = 0f; }
            else if (v.souvenirs == 2 && avant <= 0.2f && Valeur > 0.2f) { v.souvenirs = 0; v.clair = 0.8f; }
            else if (v.clair <= 0f && v.souvenirs == 0) v.nombre = 0;
        }
    }
    private void Oublier() { if (vitres != null) foreach (var v in vitres) if (v != null) { v.nombre = v.souvenirs = 0; v.clair = 0f; } }
}
