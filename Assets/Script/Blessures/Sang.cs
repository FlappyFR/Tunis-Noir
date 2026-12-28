using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Le sang : une tache qui s'agrandit doucement sur le vêtement, quelques traces au sol, une flaque sous quelqu'un qui agonise.
/// Volontairement sobre. Visible = faux le retire partout (option du jeu, gardée d'une partie à l'autre).
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class Sang : MonoBehaviour
{
    private const string Materiau = "Sang/Sang", Option = "MontrerLeSang";
    private const int SurLesCorps = 48, AuSolMaximum = 60;

    private class Tache
    {
        public DecalProjector projecteur;
        public Blessures.Plaie plaie;
        public Vector3 point;       // dans le repère de l'os
        public Quaternion rotation;
        public float debut, finale, duree;
        public bool sol;
        public float lave, regarde; // effacé par la pluie ou le sable ; prochain coup d'œil vers le ciel
        public bool abrite;
    }

    private static Sang instance;
    private static bool? visible;
    private readonly List<Tache> corps = new List<Tache>(), sols = new List<Tache>();
    private Material materiau;
    private int prochainCorps, prochainSol;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; visible = null; }

    /// <summary>Option : montrer le sang.</summary>
    public static bool Visible
    {
        get => visible ??= PlayerPrefs.GetInt(Option, 1) == 1;
        set { visible = value; PlayerPrefs.SetInt(Option, value ? 1 : 0); if (instance != null) instance.Montrer(value); }
    }

    /// <summary>Taches visibles sur les corps, puis au sol (essais).</summary>
    public static int NombreSurLesCorps => instance == null ? 0 : Compter(instance.corps);
    public static int NombreAuSol => instance == null ? 0 : Compter(instance.sols);
    /// <summary>Largeur de la tache de cette plaie, en mètres. 0 si elle n'en a pas.</summary>
    public static float LargeurDe(Blessures.Plaie p)
    {
        if (instance != null) foreach (var t in instance.corps) if (t.plaie == p && t.projecteur.gameObject.activeSelf) return t.projecteur.size.x;
        return 0f;
    }

    private static int Compter(List<Tache> l) { int n = 0; foreach (var t in l) if (t.projecteur.gameObject.activeSelf) n++; return n; }

    private static bool Pret()
    {
        if (!Visible) return false;
        if (instance != null) return instance.materiau != null;
        instance = new GameObject("Sang").AddComponent<Sang>();
        instance.materiau = Resources.Load<Material>(Materiau);
        if (instance.materiau == null) Debug.LogWarning("Matériau du sang introuvable : Resources/" + Materiau);
        return instance.materiau != null;
    }

    /// <summary>Charge le sang avant la première balle : sinon l'image saute au premier tir.</summary>
    public static void Preparer()
    {
        if (instance != null || !Application.isPlaying || !Pret()) return;
        for (int i = 0; i < 4; i++) instance.Creer(instance.corps);
    }

    /// <summary>La tache d'une plaie, sur le vêtement. Elle grandit selon ce qu'elle saigne.</summary>
    public static void SurLeCorps(Blessures.Plaie plaie, float saignement)
    {
        if (plaie?.os == null || !Pret()) return;
        var t = instance.Prendre(instance.corps, SurLesCorps, ref instance.prochainCorps);
        t.plaie = plaie;
        Vector3 d = plaie.Direction;
        // Le dessin coule vers le bas : le haut de l'image suit le haut du corps
        Quaternion r = Quaternion.LookRotation(d, Mathf.Abs(d.y) > 0.9f ? plaie.os.forward : Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));
        t.rotation = Quaternion.Inverse(plaie.os.rotation) * r;
        t.point = plaie.pointLocal;
        bool membre = CalculImpact.EstUneJambe(plaie.zone) || CalculImpact.EstUnBras(plaie.zone);
        t.finale = Mathf.Min(membre ? 0.12f : 0.24f, 0.07f + 0.09f * Mathf.Sqrt(saignement)) * Random.Range(0.9f, 1.1f);
        t.duree = Mathf.Lerp(40f, 14f, Mathf.Clamp01(saignement / 3f));
        Choisir(t, Random.Range(0, 4));
        // Le dessin commence à la peau : la main posée dessus reste propre
        float profondeur = membre ? 0.07f : 0.11f;
        t.projecteur.size = new Vector3(0.02f, 0.02f, profondeur);
        t.projecteur.pivot = new Vector3(0f, 0f, profondeur * 0.5f - 0.012f);
        t.projecteur.transform.SetPositionAndRotation(plaie.Point, r);
        t.projecteur.gameObject.SetActive(true);
    }

    /// <summary>Quelques gouttes au sol. largeur en mètres.</summary>
    public static bool Goutter(Vector3 depuis, float largeur) => Poser(depuis, largeur, Random.Range(8, 16), 0.15f, 1f);

    /// <summary>Une flaque qui s'étale sous un corps, en « duree » secondes.</summary>
    public static bool Flaque(Vector3 depuis, float largeur, float duree) => Poser(depuis, largeur, Random.Range(4, 6), duree, 0.15f);

    private static readonly RaycastHit[] touches = new RaycastHit[8];
    private static bool Poser(Vector3 depuis, float largeur, int numero, float duree, float debut)
    {
        if (!Pret()) return false;
        int n = Physics.RaycastNonAlloc(depuis + Vector3.up * 0.3f, Vector3.down, touches, 2.5f, ~0, QueryTriggerInteraction.Ignore), mieux = -1;
        for (int i = 0; i < n; i++)
        {
            // Le sol seulement : ni les gens, ni ce qui bouge
            if (touches[i].rigidbody != null || touches[i].collider is CharacterController || touches[i].normal.y < 0.5f) continue;
            if (mieux < 0 || touches[i].distance < touches[mieux].distance) mieux = i;
        }
        if (mieux < 0) return false;
        Mur(touches[mieux].point, touches[mieux].normal, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), largeur, numero, duree, debut);
        return true;
    }

    /// <summary>La trace d'une main qui glisse sur un mur. bas : le sens du glissement.</summary>
    public static void TraceDeMain(Vector3 point, Vector3 normale, float largeur = 0.16f) { if (Pret()) Mur(point, normale, Quaternion.identity, largeur, Random.Range(6, 8), 0.3f, 0.6f); }

    private static void Mur(Vector3 point, Vector3 normale, Quaternion tour, float largeur, int numero, float duree, float debut)
    {
        var t = instance.Prendre(instance.sols, AuSolMaximum, ref instance.prochainSol);
        (t.sol, t.finale, t.duree) = (true, largeur, duree);
        Choisir(t, numero);
        t.projecteur.size = new Vector3(largeur * debut, largeur * debut, 0.12f);
        t.projecteur.transform.SetPositionAndRotation(point, Quaternion.LookRotation(-normale, Mathf.Abs(normale.y) > 0.9f ? Vector3.forward : Vector3.up) * tour);
        t.projecteur.gameObject.SetActive(true);
    }

    /// <summary>Retire les taches de ces plaies (soins complets, essais).</summary>
    public static void Effacer(Transform personne)
    {
        if (instance == null) return;
        foreach (var t in instance.corps) if (t.plaie?.os != null && t.plaie.os.IsChildOf(personne)) { t.plaie = null; t.projecteur.gameObject.SetActive(false); }
    }

    /// <summary>Nettoie tout : corps et sol.</summary>
    public static void ToutEffacer()
    {
        if (instance == null) return;
        foreach (var t in instance.corps) { t.plaie = null; t.projecteur.gameObject.SetActive(false); }
        foreach (var t in instance.sols) t.projecteur.gameObject.SetActive(false);
    }

    private static void Choisir(Tache t, int numero)
    {
        t.debut = Time.time; t.lave = t.regarde = 0f; t.projecteur.fadeFactor = 1f;
        t.projecteur.uvScale = new Vector2(0.25f, 0.25f);
        t.projecteur.uvBias = new Vector2(numero % 4 * 0.25f, (3 - numero / 4) * 0.25f);
    }

    private void Montrer(bool oui) { if (!oui) ToutEffacer(); }

    private Tache Prendre(List<Tache> l, int maximum, ref int prochain)
    {
        if (l.Count >= maximum) { prochain %= l.Count; return l[prochain++]; }
        foreach (var t in l) if (!t.projecteur.gameObject.activeSelf) return t;
        return Creer(l);
    }

    private Tache Creer(List<Tache> l)
    {
        var objet = new GameObject("Tache " + (l.Count + 1));
        objet.SetActive(false);
        objet.transform.SetParent(transform, false);
        var p = objet.AddComponent<DecalProjector>();
        p.material = materiau;
        p.pivot = Vector3.zero;
        p.drawDistance = 60f;
        p.fadeScale = 0.85f;
        p.startAngleFade = 60f; // rien au dos ni sur les côtés
        p.endAngleFade = 85f;
        var nouvelle = new Tache { projecteur = p };
        l.Add(nouvelle);
        return nouvelle;
    }

    // Après les animations, l'IK et la physique
    private void LateUpdate()
    {
        float efface = TracesEffacees.Maintenant * Time.deltaTime;
        if (efface > 0f) { foreach (var t in sols) Laver(t, efface); foreach (var t in corps) Laver(t, efface); }
        foreach (var t in corps)
        {
            if (!t.projecteur.gameObject.activeSelf) continue;
            var os = t.plaie?.os;
            if (os == null || !os.gameObject.activeInHierarchy) { t.plaie = null; t.projecteur.gameObject.SetActive(false); continue; }
            Grandir(t, 0.02f);
            t.projecteur.transform.SetPositionAndRotation(os.TransformPoint(t.point), os.rotation * t.rotation);
        }
        foreach (var t in sols) if (t.projecteur.gameObject.activeSelf && Time.time - t.debut < t.duree + 0.5f) Grandir(t, t.projecteur.size.x);
    }

    // Dehors seulement. Sur les gens, une plaie qui n'est pas soignée tache encore
    private static void Laver(Tache t, float efface)
    {
        if (!t.projecteur.gameObject.activeSelf) return;
        if (Time.time >= t.regarde) { t.regarde = Time.time + 1.5f; t.abrite = CarteAbri.Abrite(t.projecteur.transform.position + Vector3.up * (t.sol ? 0.4f : 0.9f)); }
        if (t.abrite) return;
        float reste = t.sol || t.plaie == null || t.plaie.soignee ? 0f : 0.45f;
        t.lave = Mathf.Min(1f - reste, t.lave + efface);
        t.projecteur.fadeFactor = 1f - t.lave;
        if (t.lave >= 1f) { t.plaie = null; t.projecteur.gameObject.SetActive(false); }
    }

    private static void Grandir(Tache t, float debut)
    {
        // Vite au début, puis de plus en plus lentement
        float k = Mathf.Clamp01((Time.time - t.debut) / t.duree);
        if (t.plaie != null && t.plaie.soignee) k = Mathf.Min(k, Mathf.InverseLerp(0f, t.finale, t.projecteur.size.x));
        float l = t.sol ? Mathf.Lerp(t.projecteur.size.x, t.finale, k * k * 0.2f + (k >= 1f ? 1f : 0f)) : Mathf.Lerp(debut, t.finale, 1f - (1f - k) * (1f - k));
        if (l > t.projecteur.size.x) t.projecteur.size = new Vector3(l, l, t.projecteur.size.z);
    }
}
