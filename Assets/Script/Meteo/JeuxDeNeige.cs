using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ce que fait la rue sous la neige (docs/METEO.md, partie 8) : quelqu'un s'arrête au milieu, la main ouverte ; plus tard, des boules de neige volent entre des gens qui ne se parlaient plus.
/// Rien pendant une fuite, un combat ou une blessure, et rien du tout le reste de l'année.
/// </summary>
[AddComponentMenu("")] // créé avec NuitDeNeige
[DefaultExecutionOrder(-24)] // après PassantMeteo, avant PedestrianAI
public class JeuxDeNeige : MonoBehaviour
{
    public const float Bataille = 1.2f; // heures après les premiers flocons
    private class Reveur { public PedestrianAI ia; public CorpsPNJ corps; public Vector3 place, face; public float fin; public bool filme; public GameObject telephone; }
    private static readonly List<Reveur> reveurs = new List<Reveur>();
    private static (CorpsPNJ qui, Transform vers, float quand) geste;
    private static readonly HashSet<EntityId> dejaFait = new HashSet<EntityId>();
    public static int Emerveilles => reveurs.Count;
    public static int Lancees { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { reveurs.Clear(); dejaFait.Clear(); pistes.Clear(); partis.Clear(); geste = default; Lancees = 0; }

    // Les passants laissent aussi leurs pas : on peut suivre quelqu'un
    private static readonly Dictionary<CorpsPNJ, System.Action<int>> pistes = new Dictionary<CorpsPNJ, System.Action<int>>();
    private static readonly List<CorpsPNJ> partis = new List<CorpsPNJ>();
    private static void Pister()
    {
        bool neige = NuitDeNeige.Neige > 0f;
        foreach (var p in pistes) if (p.Key == null || !neige || !OeilDuJoueur.Pres(p.Key.transform.position, EmpreintesNeige.Loin + 8f)) partis.Add(p.Key);
        foreach (var c in partis) { if (c != null) c.Animation.PiedPose -= pistes[c]; pistes.Remove(c); }
        partis.Clear();
        if (!neige) return;
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || !c.Valide || pistes.ContainsKey(c) || !OeilDuJoueur.Pres(c.transform.position, EmpreintesNeige.Loin)) continue;
            var q = c; System.Action<int> pas = pied => { if (!q.Debout || !q.Squelette.Valide) return; var j = q.Squelette.Jambes[pied]; EmpreintesNeige.Marcher(q.Moteur, j.bas.position, j.pointe.position - j.bas.position); };
            c.Animation.PiedPose += pas; pistes[c] = pas;
        }
    }

    private float prochain, prochaineBoule, prochainePiste;
    private void Update()
    {
        EmpreintesNeige.Fondre();
        if ((NuitDeNeige.Neige > 0f || pistes.Count > 0) && Time.time >= prochainePiste) { prochainePiste = Time.time + 0.5f; Pister(); }
        if (!NuitDeNeige.EnCours) { foreach (var r in reveurs) if (r.telephone != null) Destroy(r.telephone); reveurs.Clear(); dejaFait.Clear(); return; }
        for (int i = reveurs.Count - 1; i >= 0; i--)
        {
            var r = reveurs[i];
            if (r.telephone != null) r.telephone.SetActive(r.corps != null && r.corps.Debout);
            if (r.ia == null || Time.time > r.fin || r.ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle)) { if (r.telephone != null) Destroy(r.telephone); reveurs.RemoveAt(i); continue; }
            r.ia.Aller(r.place, 0.8f, 0.4f, r.face);
        }
        Tirer();
        if (Time.time < prochain) return;
        prochain = Time.time + 0.7f;
        var j = JoueurDansLaRue.Lire();
        if (!j.existe) return;
        // Un seul d'abord, puis d'autres
        if (reveurs.Count < (NuitDeNeige.Depuis < 0.3f ? 1 : 3)) Arreter(j.tete);
        if (NuitDeNeige.Depuis > Bataille && NuitDeNeige.Treve && geste.qui == null && Time.time > prochaineBoule) { prochaineBoule = Time.time + Random.Range(3f, 8f); Viser(j); }
    }

    private static bool Libre(CorpsPNJ c) => c != null && c.Debout && c.Valide && (!c.TryGetComponent<CombattantPNJ>(out var k) || k.Choix == Decision.Calme);

    private static void Arreter(Vector3 joueur)
    {
        PedestrianAI qui = null; float mieux = 30f * 30f;
        foreach (var p in PedestrianAI.All)
        {
            if (p == null || p.CurrentState != PedestrianAI.State.Walking || p.TryGetComponent<Reconnaissance>(out _) || dejaFait.Contains(p.GetEntityId()) || CarteAbri.Abrite(p.transform.position + Vector3.up * 1.7f)) continue;
            float d = (p.transform.position - joueur).sqrMagnitude;
            if (d < mieux) (mieux, qui) = (d, p);
        }
        if (qui == null || !qui.TryGetComponent<CorpsPNJ>(out var c) || !Libre(c)) return;
        dejaFait.Add(qui.GetEntityId());
        reveurs.Add(new Reveur { ia = qui, corps = c, place = qui.transform.position, face = qui.transform.forward, filme = reveurs.Count > 0, fin = Time.time + Random.Range(9f, 16f) });
    }

    private void LateUpdate()
    {
        // La tête en l'air, et une main ouverte devant lui
        foreach (var r in reveurs)
        {
            if (r.corps == null || !r.corps.Valide || !r.corps.Squelette.Valide) continue;
            Transform t = r.corps.transform;
            if (r.filme) { Filmer(r, t); continue; }
            float tour = Mathf.Repeat(Time.time * 0.13f + r.place.x, 1f);
            Vector3 paume = t.position + t.forward * 0.42f + t.right * 0.17f + Vector3.up * 1.18f;
            r.corps.Mains.Poser(1, paume, Vector3.down, t.forward, 1f, 0.5f);
            r.corps.Regard.Attirer(1, tour < 0.6f ? t.position + t.forward * 2.2f + Vector3.up * 3.4f : paume, 0.3f);
        }
    }

    // Les autres lèvent leur téléphone
    private static Material ecran;
    private static void Filmer(Reveur r, Transform t)
    {
        Vector3 main = t.position + t.forward * 0.44f + t.right * 0.1f + Vector3.up * 1.52f;
        r.corps.Mains.Poser(1, main - Vector3.up * 0.05f, t.forward, Vector3.up, 1f, 0.5f);
        r.corps.Regard.Attirer(1, main, 0.3f);
        if (r.telephone == null)
        {
            r.telephone = GameObject.CreatePrimitive(PrimitiveType.Cube); r.telephone.name = "Téléphone levé"; Destroy(r.telephone.GetComponent<Collider>());
            if (ecran == null) { ecran = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave }; ecran.SetColor("_BaseColor", Color.black); ecran.EnableKeyword("_EMISSION"); ecran.SetColor("_EmissionColor", new Color(0.35f, 0.42f, 0.55f)); }
            r.telephone.GetComponent<Renderer>().sharedMaterial = ecran; r.telephone.transform.localScale = new Vector3(0.075f, 0.155f, 0.009f); r.telephone.AddComponent<DansLaMain>().corps = r.corps;
        }
    }
    // Après les bras : le téléphone est dans la main, pas là où elle était
    [DefaultExecutionOrder(1000)]
    private class DansLaMain : MonoBehaviour
    {
        public CorpsPNJ corps;
        private void LateUpdate() { if (corps == null || !corps.Squelette.Valide) { Destroy(gameObject); return; } Transform t = corps.transform; transform.SetPositionAndRotation(corps.Squelette.Bras[1].bas.position + Vector3.up * 0.1f + t.forward * 0.03f, Quaternion.LookRotation(t.forward)); }
    }

    // ------------------------------------------------------------------
    // La bataille
    // ------------------------------------------------------------------

    private static void Viser(in JoueurDansLaRue j)
    {
        CorpsPNJ a = null; Transform but = null; float mieux = float.MaxValue;
        foreach (var c in CorpsPNJ.Tous)
        {
            if (!Libre(c) || (c.transform.position - j.tete).sqrMagnitude > 625f || c.TryGetComponent<FichePNJ>(out var f) && f.Policier || CarteAbri.Abrite(c.transform.position + Vector3.up * 1.7f)) continue;
            float h = Random.value;
            // L'ami du vieux monsieur commence toujours
            if (c.TryGetComponent<HabitantMeteo>(out var hab) && hab.role == RoleDeRue.SonAmi) h -= 0.5f;
            if (h > mieux) continue;
            Transform t = Cible(c, j);
            if (t != null) (mieux, a, but) = (h, c, t);
        }
        if (a == null) return;
        geste = (a, but, Time.time + 0.42f);
        a.Regard.Attirer(2, but.position + Vector3.up * 1.3f, 1.2f);
        GesteSocial.De(a.gameObject).Jouer(GesteDeRue.MainLevee, () => but != null ? but.position + Vector3.up * 1.3f : Vector3.zero);
    }

    private static Transform Cible(CorpsPNJ de, in JoueurDansLaRue j)
    {
        Vector3 o = de.transform.position + Vector3.up * 1.7f;
        bool Peut(Vector3 p) { Vector3 v = p - o; return v.sqrMagnitude is > 9f and < 144f && Vector3.Angle(de.transform.forward, Vector3.ProjectOnPlane(v, Vector3.up)) < 100f; }
        // Le joueur aussi, une fois sur quatre, si on ne le craint pas
        if (!j.enVoiture && j.Tranquille && Random.value < 0.25f && Peut(j.tete) && LaRue.PremiereImpression(Quartier.De(j.tete)).y < ReglagesRue.ParDefaut.peurHaute) return j.racine;
        foreach (var c in CorpsPNJ.Tous) if (c != de && Libre(c) && Peut(c.transform.position + Vector3.up * 1.3f) && !(c.TryGetComponent<FichePNJ>(out var f) && f.Policier)) return c.transform;
        return null;
    }

    private static void Tirer()
    {
        if (geste.qui == null || Time.time < geste.quand) return;
        var (qui, vers, _) = geste; geste = default;
        if (!Libre(qui) || vers == null || !qui.Squelette.Valide) return;
        Vector3 main = qui.Squelette.Bras[1].bas.position + qui.transform.forward * 0.1f + Vector3.up * 0.08f;
        BouleDeNeige.Lancer(main, vers.position + Vector3.up * Random.Range(0.9f, 1.5f) + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.25f, qui.transform);
        Lancees++;
    }

    /// <summary>Il en a pris une : il se retourne, et répondra peut-être.</summary>
    internal static void Touche(CorpsPNJ c, Transform par)
    {
        if (!Libre(c) || par == null) return;
        c.Regard.Attirer(2, par.position + Vector3.up * 1.6f, 1.5f);
        if (geste.qui == null && Random.value < 0.6f) { var t = par; geste = (c, t, Time.time + 1.3f); GesteSocial.De(c.gameObject).Jouer(GesteDeRue.MainLevee, () => t != null ? t.position + Vector3.up * 1.3f : Vector3.zero); }
    }
}
