using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// L'orage (docs/METEO.md, parties 2 et 10) : le ciel vire au violet, un premier grondement 60 s avant la pluie, un à trois éclairs par minute, et le tonnerre qui arrive après, à 340 m/s.
/// Une fois sur quatre il grêle pendant 40 s ; 35 fois sur cent, un quartier perd le courant. Jamais plus de trois flashs par seconde. La foudre ne touche jamais personne.
/// </summary>
public static class Foudre
{
    private const double Seconde = 1d / 150d; // en heures de jeu
    /// <summary>Entre deux flashs : jamais plus de trois par seconde.</summary>
    public const float EntreDeuxFlashs = 0.36f;
    public const float DureeDeLaGrele = 40f;

    /// <summary>L'orage arrive, de 0 à 1 : le ciel vire au violet avant la première goutte.</summary>
    public static float Approche { get; private set; }
    /// <summary>Un éclair : où il est, et à combien de kilomètres du joueur.</summary>
    public static event Action<Vector3, float> EclairVu;
    /// <summary>Le tonnerre arrive aux oreilles du joueur, d'aussi loin (km).</summary>
    public static event Action<float> Tonnerre;
    /// <summary>La foudre vient de tomber sur ce pylône.</summary>
    public static event Action<PointDeFoudre> Tombee;
    /// <summary>Tous les flashs montrés, à la seconde près (essais).</summary>
    public static event Action Flash;

    [Serializable] public class Donnees { public bool enCours; public double debut, greleDe = -1d; public int eclairs; }
    public static Donnees D { get; private set; } = new Donnees();
    public static bool Grele => D.greleDe >= 0d && HeureJeu.Total >= D.greleDe && HeureJeu.Total < D.greleDe + DureeDeLaGrele * Seconde;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Approche = 0f; D = new Donnees(); EclairVu = null; Tonnerre = null; Tombee = null; Flash = null; instance = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Ecouter()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("orage", D);
        EtatTelephone.Charge += () => D = EtatTelephone.Actuel.Lire<Donnees>("orage");
        D = EtatTelephone.Actuel.Lire<Donnees>("orage");
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer() { instance = new GameObject("Foudre").AddComponent<Battement>(); UnityEngine.Object.DontDestroyOnLoad(instance.gameObject); }
    private static Battement instance;

    /// <summary>Un nouvel orage : même partie, même heure, même grêle et même coupure.</summary>
    public static void Commencer(double debut)
    {
        long n = (long)Math.Floor(debut * 4d);
        D = new Donnees { enCours = true, debut = debut, greleDe = Hasard.De("grele", n) < 0.25f ? debut + (20d + 40d * Hasard.De("grele quand", n)) * Seconde : -1d };
        if (Hasard.De("coupure", n) >= 0.35f) return;
        var quartiers = new List<string> { Quartier.Ailleurs }; quartiers.AddRange(Quartier.Noms);
        ReseauElectrique.Couper(quartiers[Hasard.Entier("coupure ou", quartiers.Count, n)], debut + (30d + 90d * Hasard.De("coupure quand", n)) * Seconde, 3f + 5f * Hasard.De("coupure duree", n), "orage");
    }

    /// <summary>Un éclair, à cette distance (km). Négatif : au hasard. Rend le retard du tonnerre, en secondes.</summary>
    public static float Declencher(float km = -1f, float cap = -1f, PointDeFoudre sur = null) => instance != null ? instance.Declencher(km, cap, sur) : 0f;
    /// <summary>Fait grêler maintenant (panneau, essais).</summary>
    public static void Greler() => D.greleDe = HeureJeu.Total;

    [DefaultExecutionOrder(-990)] // après la météo, avant le ciel
    private class Battement : MonoBehaviour
    {
        private struct Bruit { public float quand, km, cap; }
        private readonly List<Bruit> bruits = new List<Bruit>();
        private readonly List<(float quand, float force)> flashs = new List<(float, float)>();
        private float prochain = -1f, prochaineLecture, dernierFlash = -10f, flash, montre, prochaineBosse;
        private double premiere = double.PositiveInfinity;
        private bool gronde;
        private int passage;
        private Light lampe;
        private LineRenderer[] traits;
        private Material matiere;

        private void OnDestroy() { if (matiere != null) Destroy(matiere); }

        private void Update()
        {
            ReseauElectrique.Rafraichir();
            float dt = Time.deltaTime;
            var e = Meteo.Etat;
            bool orage = Meteo.Actif && e.orage;
            if (!Meteo.Actif) { if (Approche > 0f || CielMeteo.Eclair > 0f || Precipitations.Grele > 0f || bruits.Count > 0) Couper(); return; }
            Annoncer();
            if (orage != D.enCours) { if (orage) Commencer(HeureJeu.Total); else D.enCours = false; prochain = -1f; }
            if (orage)
            {
                // Un à trois par minute
                if (prochain < 0f) prochain = Time.time + UnityEngine.Random.Range(4f, 20f);
                if (Time.time >= prochain) { prochain = Time.time + UnityEngine.Random.Range(20f, 60f); Declencher(-1f, -1f, null); }
            }
            Greloter(dt);
            Eclairer(dt);
            for (int i = bruits.Count - 1; i >= 0; i--) if (Time.time >= bruits[i].quand) { Tonner(bruits[i]); bruits.RemoveAt(i); }
        }

        private void Couper()
        {
            Approche = CielMeteo.Eclair = Precipitations.Grele = flash = 0f;
            bruits.Clear(); flashs.Clear();
            if (lampe != null) lampe.enabled = false;
            Montrer(false);
        }

        // Deux minutes avant : le ciel change. Une minute avant la pluie : le premier grondement
        private void Annoncer()
        {
            if (Time.time >= prochaineLecture)
            {
                prochaineLecture = Time.time + 1f;
                premiere = double.PositiveInfinity;
                double t = HeureJeu.Total;
                for (double h = 0d; h <= 1.2d && double.IsInfinity(premiere); h += 0.04d) if (Meteo.A(t + h).orage) premiere = t + h;
                // L'orage compte à partir de ses premières gouttes
                while (!double.IsInfinity(premiere) && premiere > t && Meteo.A(premiere - 0.02d).pluie > 0.3f) premiere -= 0.02d;
            }
            float avant = (float)((premiere - HeureJeu.Total) / Seconde);
            Approche = Meteo.Etat.orage ? 1f : float.IsInfinity(avant) ? 0f : EtatMeteo.Passage(150f, 45f, avant);
            if (Meteo.Etat.orage || float.IsInfinity(avant) || avant > 70f) { gronde = false; return; }
            if (gronde || avant > 60f) return;
            gronde = true;
            Tonner(new Bruit { km = 7f, cap = Meteo.Etat.direction });
        }

        internal float Declencher(float km, float cap, PointDeFoudre sur)
        {
            var oeil = OeilDuJoueur.Camera;
            if (oeil == null) return 0f;
            Vector3 o = oeil.transform.position, lieu;
            // Une fois sur six, elle tombe sur un pylône prévu, loin de tout le monde
            if (sur == null && km < 0f && UnityEngine.Random.value < 0.17f)
                foreach (var p in PointDeFoudre.Tous) if ((p.transform.position - o).sqrMagnitude < 600f * 600f && p.Libre) { sur = p; break; }
            if (sur != null && !sur.Libre) sur = null;
            if (sur != null) { lieu = sur.transform.position; km = Vector3.Distance(lieu, o) / 1000f; }
            else
            {
                if (km < 0f) km = Mathf.Lerp(0.4f, 6f, Mathf.Pow(UnityEngine.Random.value, 1.3f));
                if (cap < 0f) cap = UnityEngine.Random.value * 360f;
                lieu = o + Quaternion.Euler(0f, cap, 0f) * Vector3.forward * (km * 1000f);
            }
            D.eclairs++;
            bool doux = OptionsDuJoueur.Actuelles.eclairsReduits;
            float force = Mathf.Clamp(1.15f - km / 7f, 0.2f, 1f), quand = Mathf.Max(Time.time, dernierFlash + EntreDeuxFlashs);
            int coups = doux ? 1 : UnityEngine.Random.Range(1, 4);
            for (int i = 0; i < coups; i++) { flashs.Add((quand, force * (i == 0 ? 1f : UnityEngine.Random.Range(0.45f, 0.85f)))); dernierFlash = quand; quand += EntreDeuxFlashs + UnityEngine.Random.Range(0f, 0.12f); }
            // Un éclair sur trois reste dans les nuages
            if (!doux && (sur != null || km < 5f && UnityEngine.Random.value < 0.67f)) Dessiner(o, lieu, km, sur != null);
            Vector3 d = Vector3.ProjectOnPlane(lieu - o, Vector3.up);
            float retard = km * 1000f / 340f;
            bruits.Add(new Bruit { quand = Time.time + retard, km = km, cap = Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward).eulerAngles.y });
            Placer(o, d.normalized, force);
            EclairVu?.Invoke(lieu, km);
            if (sur != null) Tombee?.Invoke(sur);
            return retard;
        }

        // ------------------------------------------------------------------
        // La lumière : elle découpe la rue une fraction de seconde
        // ------------------------------------------------------------------

        private void Placer(Vector3 o, Vector3 d, float force)
        {
            if (lampe == null)
            {
                lampe = new GameObject("Éclair").AddComponent<Light>();
                lampe.transform.SetParent(transform, false);
                (lampe.type, lampe.spotAngle, lampe.innerSpotAngle, lampe.range, lampe.color, lampe.shadows, lampe.shadowStrength, lampe.renderMode) = (LightType.Spot, 120f, 110f, 260f, new Color(0.72f, 0.80f, 1f), LightShadows.Hard, 1f, LightRenderMode.ForcePixel);
                lampe.enabled = false;
            }
            if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            lampe.transform.position = o + d * 55f + Vector3.up * 75f;
            lampe.transform.rotation = Quaternion.LookRotation(o - lampe.transform.position);
        }

        private void Eclairer(float dt)
        {
            bool doux = OptionsDuJoueur.Actuelles.eclairsReduits;
            flash = Mathf.MoveTowards(flash * Mathf.Exp(-dt / (doux ? 0.5f : 0.09f)), 0f, dt * 0.05f);
            for (int i = flashs.Count - 1; i >= 0; i--)
            {
                if (Time.time < flashs[i].quand) continue;
                flash = Mathf.Max(flash, flashs[i].force * (doux ? 0.3f : 1f));
                flashs.RemoveAt(i);
                Flash?.Invoke();
            }
            // Réduits : une lueur qui monte doucement, jamais un coup de lumière
            CielMeteo.Eclair = doux ? Mathf.MoveTowards(CielMeteo.Eclair, flash, dt * 0.9f) : flash;
            if (lampe != null)
            {
                lampe.enabled = CielMeteo.Eclair > 0.02f;
                lampe.intensity = CielMeteo.Eclair * 26000f;
            }
            if (montre > 0f && (montre -= dt) <= 0f) Montrer(false);
            else if (montre > 0f) matiere.SetFloat("_Force", Mathf.Clamp01(flash * 1.6f + montre));
        }

        // ------------------------------------------------------------------
        // Le trait dans le ciel
        // ------------------------------------------------------------------

        private void Dessiner(Vector3 o, Vector3 lieu, float km, bool touche)
        {
            var shader = Resources.Load<Shader>("Meteo/Eclair");
            if (shader == null) return;
            if (traits == null)
            {
                matiere = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                traits = new LineRenderer[4];
                for (int i = 0; i < traits.Length; i++)
                {
                    var t = traits[i] = new GameObject("Trait").AddComponent<LineRenderer>();
                    t.transform.SetParent(transform, false);
                    (t.sharedMaterial, t.useWorldSpace, t.shadowCastingMode, t.receiveShadows, t.numCornerVertices) = (matiere, true, UnityEngine.Rendering.ShadowCastingMode.Off, false, 0);
                }
            }
            // Dessiné plus près qu'il n'est, à la même taille à l'écran
            float vrai = Mathf.Max(60f, km * 1000f), ici = touche ? vrai : Mathf.Min(vrai, 420f), taille = ici / vrai;
            Vector3 d = Vector3.ProjectOnPlane(lieu - o, Vector3.up).normalized, bas = touche ? lieu : o + d * ici + Vector3.down * (2f * taille), haut = bas + Vector3.up * (Mathf.Min(900f, vrai * 1.1f) * taille) + Vector3.Cross(d, Vector3.up) * (UnityEngine.Random.Range(-180f, 180f) * taille);
            float large = Mathf.Max(0.25f, 1.6f * taille * Mathf.Clamp(km, 0.5f, 4f));
            Vector3[] tronc = Casser(haut, bas, 34, 0.09f, d);
            Poser(traits[0], tronc, large);
            for (int i = 1; i < traits.Length; i++)
            {
                int k = UnityEngine.Random.Range(5, 24);
                Vector3 bout = tronc[k] + (bas - haut) * UnityEngine.Random.Range(0.15f, 0.35f) + Vector3.Cross(d, Vector3.up) * ((haut - bas).magnitude * UnityEngine.Random.Range(-0.28f, 0.28f));
                Poser(traits[i], Casser(tronc[k], bout, 12, 0.12f, d), large * 0.45f);
            }
            montre = 0.32f;
            Montrer(true);
        }
        private static Vector3[] Casser(Vector3 a, Vector3 b, int n, float ecart, Vector3 vue)
        {
            var p = new Vector3[n]; float l = (b - a).magnitude, x = 0f; Vector3 cote = Vector3.Cross(vue, (b - a).normalized);
            for (int i = 0; i < n; i++) { float t = i / (n - 1f); x = Mathf.Lerp(x, UnityEngine.Random.Range(-ecart, ecart) * l, 0.45f) ; p[i] = Vector3.Lerp(a, b, t) + cote * (x * Mathf.Sin(t * Mathf.PI)); }
            return p;
        }
        private static void Poser(LineRenderer t, Vector3[] p, float large) { t.positionCount = p.Length; t.SetPositions(p); (t.startWidth, t.endWidth) = (large, large * 0.35f); }
        private void Montrer(bool oui) { if (traits != null) foreach (var t in traits) t.enabled = oui; }

        // ------------------------------------------------------------------
        // Le tonnerre
        // ------------------------------------------------------------------

        private void Tonner(in Bruit b)
        {
            var s = SonsDeMeteo.ParDefaut;
            var oeil = OeilDuJoueur.Camera;
            Vector3 o = oeil != null ? oeil.transform.position : Vector3.zero;
            bool proche = b.km < 2f, dedans = SonMeteo.Interieur || SonMeteo.EnVoiture;
            // Plus grave et plus sourd quand il vient de loin, ou à travers un mur
            float volume = Mathf.Clamp(1.1f - b.km / 9f, 0.25f, 1f) * (dedans ? 0.6f : 1f) * SonMeteo.Reglage, ton = Mathf.Lerp(1.05f, 0.8f, b.km / 8f) * (dedans ? 0.82f : 1f);
            if (SonMeteo.Actif) SonsDuJeu.Jouer(proche ? s.tonnerreProche : s.tonnerreLoin, o + Quaternion.Euler(0f, b.cap, 0f) * new Vector3(0f, 12f, 40f), 60f, 400f, volume, null, ton, RangSon.Chocs);
            SensMeteo.Tonner(b.km);
            Tonnerre?.Invoke(b.km);
            if (b.km > 1.5f) return;
            // Une personne sur cinq lève les yeux
            foreach (var c in CorpsPNJ.Tous) if (c != null && c.Debout && c.Valide && (c.transform.position - o).sqrMagnitude < 900f && UnityEngine.Random.value < 0.2f) c.Regard.Attirer(2, c.transform.position + Quaternion.Euler(0f, b.cap, 0f) * new Vector3(0f, 9f, 8f), 1.2f);
        }

        // ------------------------------------------------------------------
        // La grêle
        // ------------------------------------------------------------------

        private void Greloter(float dt)
        {
            bool oui = Grele;
            if (!oui && Precipitations.Grele <= 0f) return;
            Precipitations.Grele = Mathf.MoveTowards(Precipitations.Grele, oui ? 1f : 0f, dt / 4f);
            if (oui) SolMouille.Greler(dt * (float)Seconde * Precipitations.Grele);
            CartonPareBrise.Proteger(oui);
            // De minuscules bosses sur le toit et le capot de ce qui est dehors
            if (!oui || Time.time < prochaineBosse) return;
            prochaineBosse = Time.time + 0.4f;
            var j = JoueurDansLaRue.Lire();
            Vector3 o = j.existe ? j.tete : transform.position;
            int k = passage++; // et pas le numéro d'image : à 60 images par seconde, il tomberait toujours sur le même reste
            foreach (var v in LectureConduite.Toutes)
            {
                if (v == null || (v.transform.position - o).sqrMagnitude > 60f * 60f || CarteAbri.Abrite(v.transform.position + Vector3.up * 1.7f) || !v.TryGetComponent<VehicleDeformation>(out var t)) continue;
                if (k++ % 3 == 0) t.Grelonner(); // une voiture sur trois à chaque passage
            }
        }
    }
}
