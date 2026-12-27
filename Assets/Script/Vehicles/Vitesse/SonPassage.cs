using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ce que le conducteur entend de l'air : le vent, et un « vouf » du bon côté à chaque objet frôlé. Toujours entendu depuis l'habitacle, même caméra dehors.
/// Seulement pour la voiture du joueur. Lit la conduite, ne la change jamais.
/// </summary>
[DefaultExecutionOrder(18)] // après SonHabitacle
[RequireComponent(typeof(LectureConduite))]
[DisallowMultipleComponent]
public class SonPassage : MonoBehaviour
{
    /// <summary>Les « voufs » et le souffle le long des murs.</summary>
    public static bool Actif { get; set; } = true;
    public static bool Vent { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { Actif = Vent = true; }

    public struct Passage
    {
        public Collider quoi;
        /// <summary>-1 = à gauche de la voiture, 1 = à droite.</summary>
        public int cote;
        public float distance, volume;
        /// <summary>Quand l'objet est exactement à côté du conducteur (Time.timeAsDouble).</summary>
        public double moment;
        public bool voiture;
    }
    /// <summary>Un son de passage vient de partir.</summary>
    public event Action<Passage> Passe;

    private class Suivi { public Transform cle; public Collider quoi; public bool voiture, fait, garde; public float z, d, rel; public int cote; }
    private readonly List<Suivi> suivis = new List<Suivi>();
    private readonly Stack<Suivi> libres = new Stack<Suivi>();
    private static readonly Collider[] autour = new Collider[128];
    private static readonly RaycastHit[] touches = new RaycastHit[16];

    private LectureConduite c;
    private SonHabitacle habitacle;
    private EmetteurRadio radio;
    private float sousLaRadio;
    private AudioSource vent;
    private AudioLowPassFilter filtre;
    private readonly AudioSource[] murs = new AudioSource[2];
    private AudioSource[] voix;
    private int prochaineVoix;
    private readonly double[] derniers = { -9, -9, -9, -9, -9, -9 };
    private readonly double[] dernierCote = { -9, -9 };
    private readonly float[] mur = { -1f, -1f }; // distance du mur de chaque côté, -1 = aucun
    private float demiLargeur, prochaine, ferme, graine;

    /// <summary>De 0 à 1 (avant le réglage général).</summary>
    public float VolumeDuVent { get; private set; }
    public float VolumeDuMur(int cote) => murs[cote > 0 ? 1 : 0] != null ? murs[cote > 0 ? 1 : 0].volume : 0f;
    public bool Couvert { get; private set; }
    public float Clarte => filtre != null ? filtre.cutoffFrequency : 0f;

    /// <summary>volume = minimum(1, vitesse relative / 35) × (1 - distance / 4), rien sous 30 km/h.</summary>
    public static float Volume(float relative, float distance)
    {
        var r = ReglagesVitesse.ParDefaut;
        return Mathf.Abs(relative) * 3.6f < r.vitesseDesPassages ? 0f : Mathf.Min(1f, Mathf.Abs(relative) / 35f) * Mathf.Clamp01(1f - distance / r.porteeDesPassages);
    }

    private void Awake() { c = GetComponent<LectureConduite>(); graine = UnityEngine.Random.value * 50f; }
    private void Start() { TryGetComponent(out habitacle); TryGetComponent(out radio); }
    private void OnDisable() => Taire();

    private void Taire()
    {
        if (vent != null && vent.isPlaying) vent.Stop();
        foreach (var m in murs) if (m != null && m.isPlaying) m.Stop();
        foreach (var m in murs) if (m != null) m.volume = 0f;
        foreach (var s in suivis) libres.Push(s);
        suivis.Clear();
        VolumeDuVent = 0f; mur[0] = mur[1] = -1f; Couvert = false;
    }

    private AudioSource Creer(string nom, AudioClip clip)
    {
        var o = new GameObject(nom);
        o.transform.SetParent(transform, false);
        var s = o.AddComponent<AudioSource>();
        (s.clip, s.loop, s.playOnAwake, s.spatialBlend, s.dopplerLevel, s.volume) = (clip, clip != null, false, 0f, 0f, 0f);
        Mixage.Ranger(s, RangSon.Vent);
        return s;
    }

    private void Preparer(ReglagesVitesse r)
    {
        vent = Creer("Vent", r.vent);
        filtre = vent.gameObject.AddComponent<AudioLowPassFilter>();
        murs[0] = Creer("Souffle à gauche", r.souffleDuMur); murs[1] = Creer("Souffle à droite", r.souffleDuMur);
        voix = new AudioSource[8];
        for (int i = 0; i < voix.Length; i++) voix[i] = Creer("Passage " + (i + 1), null);
        demiLargeur = 0.7f;
        for (int i = 0; i < c.Voiture.WheelCount; i++)
        {
            var w = c.Voiture.GetWheelCollider(i);
            if (w != null) demiLargeur = Mathf.Max(demiLargeur, Mathf.Abs(transform.InverseTransformPoint(w.transform.position).x) + 0.13f);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var r = ReglagesVitesse.ParDefaut;
        if (habitacle == null || !habitacle.JoueurDedans || r.vent == null || (!Actif && !Vent)) { if (vent != null && (vent.isPlaying || suivis.Count > 0)) Taire(); return; }
        if (vent == null) Preparer(r);
        // Le côté entendu est celui qu'on voit : caméra tournée vers l'arrière, la droite passe à gauche
        var cam = OeilDuJoueur.Camera;
        float sens = cam != null ? Vector3.Dot(cam.transform.right, transform.right) : 1f;
        if (Time.time >= prochaine) { prochaine = Time.time + 0.05f; Chercher(r); }
        LeVent(r, dt);
        LesMurs(r, dt, sens);
        LesPassages(r, sens);
    }

    private void LeVent(ReglagesVitesse r, float dt)
    {
        float kmh = c.Corps.linearVelocity.magnitude * 3.6f, v = Mathf.Min(1f, kmh / 130f * (kmh / 130f)), ouvert = Mathf.Clamp01(habitacle.Ouverture * 2f);
        VolumeDuVent = Vent ? v * Mathf.Lerp(1f, r.ventVitreOuverte, ouvert) : 0f;
        // Des rafales lentes : l'air n'est jamais tout à fait régulier
        float rafale = 1f + 0.18f * (Mathf.PerlinNoise(Time.time * 0.45f, graine) - 0.5f) * 2f;
        // Vitre ouverte, le vent couvrirait la radio : elle reste toujours au-dessus
        sousLaRadio = Mathf.MoveTowards(sousLaRadio, radio != null && radio.Allumee && radio.Cran > 0 ? 1f : 0f, dt / 0.5f);
        float but = VolumeDuVent / r.ventVitreOuverte * r.volumeDuVent * rafale * Mathf.Lerp(1f, r.ventSousLaRadio, ouvert * sousLaRadio);
        vent.volume = Mathf.MoveTowards(vent.volume, but, dt / 0.25f);
        // Sous un toit, le son se referme d'un coup, puis se rouvre
        ferme = Mathf.MoveTowards(ferme, Couvert && Actif && kmh > r.vitesseDesPassages ? 1f : 0f, dt / 0.08f);
        filtre.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(r.clarteDuVent.x), Mathf.Log(r.clarteDuVent.y), ouvert)) * Mathf.Lerp(0.75f, 1.15f, v) * Mathf.Lerp(1f, 0.4f, ferme);
        vent.pitch = Mathf.Lerp(0.85f, 1.12f, v);
        Jouer(vent);
    }

    private static void Jouer(AudioSource s)
    {
        if (s.volume > 0.0005f) { if (!s.isPlaying) { s.timeSamples = UnityEngine.Random.Range(0, s.clip.samples); s.Play(); } }
        else if (s.isPlaying) s.Stop();
    }

    private void LesMurs(ReglagesVitesse r, float dt, float sens)
    {
        for (int i = 0; i < 2; i++)
        {
            float but = Actif && mur[i] >= 0f ? Volume(c.Vitesse, mur[i]) * r.volumeDuSouffle : 0f;
            var s = murs[i];
            s.volume = Mathf.MoveTowards(s.volume, but, dt / 0.12f);
            s.panStereo = (i == 0 ? -0.75f : 0.75f) * sens;
            s.pitch = Mathf.Lerp(0.85f, 1.2f, Mathf.Abs(c.Vitesse) / 35f);
            Jouer(s);
        }
    }

    // ------------------------------------------------------------------

    private void Chercher(ReglagesVitesse r)
    {
        float portee = r.porteeDesPassages, v = c.Corps.linearVelocity.magnitude;
        for (int i = 0; i < 2; i++) mur[i] = MurDuCote(i == 0 ? -1f : 1f, portee);
        bool avant = Couvert;
        Couvert = Toit(-0.6f) && Toit(0.6f);
        if (Couvert != avant && Actif && Volume(v, 0f) > 0f) Souffler(r, r.passagesDeVoiture, Volume(v, 0f) * 0.8f, 0f, 0.72f);

        foreach (var s in suivis) s.garde = false;
        // Entre les genoux et le toit : ni les trottoirs, ni les branches hautes. Une demi-seconde devant et derrière, pour savoir quels objets sont les plus proches
        // (deux fois plus loin : une voiture croisée arrive deux fois plus vite)
        int n = Physics.OverlapBoxNonAlloc(transform.position + transform.up * 1.1f, new Vector3(demiLargeur + portee, 0.6f, 4f + v * 1.1f), autour, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var q = autour[i];
            if (q.transform.IsChildOf(transform) || q is CharacterController || q is WheelCollider) continue;
            var autre = q.GetComponentInParent<CarController>();
            Transform cle = autre != null ? autre.transform : q.transform;
            if (autre == null)
            {
                Vector3 t = q.bounds.size;
                if (Mathf.Max(t.x, t.z) > 3f || q.GetComponentInParent<PedestrianAI>() != null) continue; // un mur : voir MurDuCote
            }
            Suivi s = null;
            // Plusieurs poteaux peuvent être un seul objet : on les distingue par leur collider
            foreach (var x in suivis) if (autre != null ? x.voiture && x.cle == cle : x.quoi == q) { s = x; break; }
            if (s == null)
            {
                s = libres.Count > 0 ? libres.Pop() : new Suivi();
                (s.cle, s.quoi, s.voiture, s.fait) = (cle, q, autre != null, false);
                suivis.Add(s);
                Placer(s);
                s.fait = s.z * s.rel < 0f; // déjà passé quand on le découvre
            }
            s.garde = true;
        }
        for (int i = suivis.Count - 1; i >= 0; i--) if (!suivis[i].garde || suivis[i].quoi == null) { libres.Push(suivis[i]); suivis.RemoveAt(i); }
    }

    // Trois rayons par côté : un poteau n'en touche qu'un, un mur au moins deux
    private float MurDuCote(float cote, float portee)
    {
        int n = 0; float d = float.MaxValue;
        for (int i = -1; i <= 1; i++)
        {
            float x = Rayon(transform.TransformPoint(0f, 1.2f, i * 1.3f), transform.right * cote, demiLargeur + portee, true);
            if (x < 0f) continue;
            n++; d = Mathf.Min(d, x);
        }
        return n >= 2 ? Mathf.Max(0f, d - demiLargeur) : -1f;
    }
    private bool Toit(float x) => Rayon(transform.TransformPoint(x, 1f, 0f), Vector3.up, 8f, false) >= 0f;

    private static float Rayon(Vector3 de, Vector3 vers, float longueur, bool long_)
    {
        float d = -1f;
        int n = Physics.RaycastNonAlloc(de, vers, touches, longueur, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var q = touches[i].collider;
            if (touches[i].rigidbody != null || q is CharacterController) continue;
            if (long_ && Mathf.Max(q.bounds.size.x, q.bounds.size.z) <= 3f) continue;
            if (d < 0f || touches[i].distance < d) d = touches[i].distance;
        }
        return d;
    }

    // Où il est par rapport au conducteur, à cet instant précis : la physique avance par pas, pas à chaque image
    private void Placer(Suivi s)
    {
        float depuis = Time.time - Time.fixedTime;
        Vector3 ici = c.Corps.position + c.Corps.linearVelocity * depuis, vitesse = c.Corps.linearVelocity, la = s.voiture ? s.cle.position : s.quoi.bounds.center;
        var corps = s.quoi.attachedRigidbody;
        if (corps != null) { if (s.voiture) la = corps.position; la += corps.linearVelocity * depuis; vitesse -= corps.linearVelocity; }
        Vector3 e = la - ici;
        s.z = Vector3.Dot(e, transform.forward);
        s.rel = Vector3.Dot(vitesse, transform.forward);
        float x = Vector3.Dot(e, transform.right);
        s.cote = x < 0f ? -1 : 1;
        float moitie = 0.9f;
        if (!s.voiture) { Vector3 b = s.quoi.bounds.extents; moitie = Mathf.Abs(transform.right.x) * b.x + Mathf.Abs(transform.right.z) * b.z; }
        s.d = Mathf.Max(0f, Mathf.Abs(x) - moitie - demiLargeur);
    }

    private void LesPassages(ReglagesVitesse r, float sens)
    {
        foreach (var s in suivis) if (s.quoi != null) Placer(s);
        if (!Actif) return;
        double ici = Time.timeAsDouble;
        foreach (var s in suivis)
        {
            if (s.fait || s.quoi == null || Mathf.Abs(s.rel) < 0.5f) continue;
            float dans = s.z / s.rel;
            // Le souffle monte pendant quelques centièmes : il part un peu avant, pour être au plus fort quand l'objet est à côté
            if (dans > (s.voiture ? 0.09f : 0.045f)) continue;
            s.fait = true;
            float volume = Volume(s.rel, s.d);
            if (dans < -0.1f || volume <= 0f) continue;
            int k = s.cote > 0 ? 1 : 0;
            // Deux morceaux du même poteau : un seul son
            if (!s.voiture && ici + dans - dernierCote[k] < 0.35f / Mathf.Abs(s.rel)) continue;
            if (!ParmiLesPlusProches(s, dans) || ici - derniers[0] < 1.0) continue;
            for (int i = 1; i < derniers.Length; i++) derniers[i - 1] = derniers[i];
            derniers[derniers.Length - 1] = ici;
            dernierCote[k] = ici + dans;
            Souffler(r, s.voiture ? r.passagesDeVoiture : r.passagesDePoteau, volume, s.cote * 0.8f * sens, 1f);
            Passe?.Invoke(new Passage { quoi = s.quoi, cote = s.cote, distance = s.d, volume = volume, moment = ici + dans, voiture = s.voiture });
        }
    }

    // Six par seconde au plus : s'il y en a davantage, seulement les six plus proches
    private bool ParmiLesPlusProches(Suivi s, float dans)
    {
        int devant = 0;
        foreach (var x in suivis)
        {
            if (x == s || x.quoi == null || Mathf.Abs(x.rel) < 0.5f) continue;
            float t = x.z / x.rel - dans;
            if (t < -0.5f || t > 0.5f || Volume(x.rel, x.d) <= 0f) continue;
            if (x.d < s.d - 0.05f || (x.d < s.d + 0.05f && t < 0f)) devant++;
        }
        return devant < derniers.Length;
    }

    private void Souffler(ReglagesVitesse r, AudioClip[] sons, float volume, float cote, float hauteur)
    {
        if (sons == null || sons.Length == 0) return;
        var s = voix[prochaineVoix = (prochaineVoix + 1) % voix.Length];
        s.Stop();
        s.clip = sons[UnityEngine.Random.Range(0, sons.Length)];
        (s.loop, s.volume, s.panStereo) = (false, volume * r.volumeDesPassages, cote);
        // Une rangée de poteaux ne doit pas ressembler à une machine
        s.pitch = hauteur * UnityEngine.Random.Range(0.95f, 1.05f);
        s.Play();
    }
}
