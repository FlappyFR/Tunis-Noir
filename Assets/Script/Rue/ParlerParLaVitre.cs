using System;
using UnityEngine;

/// <summary>
/// Quelqu'un veut parler au joueur assis dans sa voiture (docs/LA_RUE_REAGIT.md, partie 1) : il vient à la vitre du conducteur, se penche, toque si elle est fermée,
/// et parle quand elle est au moins à moitié ouverte. La fermer pendant sa phrase le vexe, sauf s'il pleut.
/// Pour tout le monde : habitant, gardien, policier, vendeur. Il suffit d'appeler Commencer avec ce qu'il a à dire.
/// </summary>
[DisallowMultipleComponent]
public class ParlerParLaVitre : MonoBehaviour
{
    private static ReglagesRue R => ReglagesRue.ParDefaut;
    public static ParlerParLaVitre De(GameObject g) => g.TryGetComponent<ParlerParLaVitre>(out var p) ? p : g.AddComponent<ParlerParLaVitre>();

    public enum Phase { Rien, Approche, Toque, Parle }
    /// <summary>Ecoute : il a pu parler. Parti : la voiture est repartie ou personne n'a ouvert. Vexe : la vitre s'est fermée pendant sa phrase.</summary>
    public enum Fin { Ecoute, Parti, Vexe }

    public Phase Actuelle { get; private set; }
    public bool EnCours => Actuelle != Phase.Rien;
    /// <summary>Séries de coups sur la vitre (essais).</summary>
    public int Coups { get; private set; }

    private CorpsPNJ corps;
    private PedestrianAI ia;
    private GesteSocial gestes;
    private EnterableVehicle voiture;
    private Habitacle habitacle;
    private EquipementVoiture equipement;
    private Func<string> suivante;
    private Action<Fin> fini;
    private Action debute;
    private string nom;
    private float debut, prochain, finDePhrase, cote;
    private bool aParle;

    /// <summary>suivante : la prochaine phrase, ou null quand il a tout dit. debute : la conversation commence vraiment. Faux : impossible maintenant.</summary>
    public bool Commencer(EnterableVehicle v, string nom, Func<string> suivante, Action debute, Action<Fin> fini)
    {
        if (EnCours || v == null || !v.TryGetComponent(out habitacle) || !v.TryGetComponent(out equipement) || !TryGetComponent(out corps) || !corps.Debout) return false;
        TryGetComponent(out ia);
        gestes = GesteSocial.De(gameObject);
        (voiture, this.nom, this.suivante, this.debute, this.fini) = (v, nom, suivante, debute, fini);
        (Actuelle, debut, Coups, aParle) = (Phase.Approche, Time.time, 0, false);
        return true;
    }

    public void Arreter() => Finir(Fin.Parti);
    private void OnDisable() { if (EnCours) Finir(Fin.Parti); }

    private void Finir(Fin f)
    {
        if (!EnCours) return;
        Actuelle = Phase.Rien;
        if (gestes != null) { gestes.Penche = 0f; gestes.Arreter(); }
        var a = fini;
        (fini, suivante, debute) = (null, null, null);
        a?.Invoke(f);
    }

    /// <summary>Là où il se tient : contre la portière du conducteur, un peu en avant de la poignée.</summary>
    private Vector3 Place => habitacle.Point(ContactVehicule.EntreeGauche);
    /// <summary>Milieu de la vitre, à la hauteur des yeux du conducteur.</summary>
    private Vector3 Vitre { get { var j = JoueurDansLaRue.Lire(); Vector3 l = voiture.transform.InverseTransformPoint(j.tete), p = voiture.transform.InverseTransformPoint(Place); return voiture.transform.TransformPoint(new Vector3(Mathf.Lerp(l.x, p.x, 0.42f), l.y - 0.06f, l.z)); } }

    private void Update()
    {
        if (!EnCours) return;
        var j = JoueurDansLaRue.Lire();
        if (voiture == null || !corps.Debout || !j.enVoiture || j.vehicule != voiture.transform || j.combat || j.vitesse * 3.6f > (Actuelle == Phase.Parle ? 20f : 6f)) { Finir(aParle ? Fin.Ecoute : Fin.Parti); return; }
        if (ia != null && ia.enabled) ia.Prendre();
        corps.Regard.Attirer(1, j.tete, 0.2f);
        bool ouverte = j.vitre >= 0.5f;
        if (Actuelle == Phase.Approche)
        {
            if (Time.time - debut > 25f) { Finir(Fin.Parti); return; }
            if (!Approcher()) return;
            (Actuelle, prochain) = (ouverte ? Phase.Parle : Phase.Toque, Time.time + 0.35f);
            if (ouverte) debute?.Invoke();
        }
        // Il reste à la vitre, penché vers le conducteur, et suit la voiture qui avance au pas
        Vector3 ecart = Vector3.ProjectOnPlane(Place - transform.position, Vector3.up);
        corps.Avancer(ecart.magnitude > 0.25f ? ecart : Vector3.zero, ecart.magnitude > 0.25f ? Mathf.Clamp(ecart.magnitude * 2f, 0.6f, 2f) : 0f, Vector3.ProjectOnPlane(j.tete - transform.position, Vector3.up));
        gestes.Penche = 26f;
        if (Actuelle == Phase.Toque)
        {
            if (ouverte) { (Actuelle, prochain) = (Phase.Parle, Time.time + 0.4f); debute?.Invoke(); return; }
            if (Time.time < prochain) return;
            if (Coups >= R.toquesMaximum) { gestes.Penche = 0f; Finir(Fin.Parti); return; }
            Coups++;
            prochain = Time.time + R.entreDeuxToques;
            gestes.Toquer(() => Vitre, () => -voiture.transform.right);
            SonsDuJeu.Jouer(SonsDeRue.ParDefaut.toque, Vitre, 1.5f, 18f, 1f, null, 1f, RangSon.Voix);
            return;
        }
        // Il parle
        if (!ouverte)
        {
            bool enPleinePhrase = Time.time < finDePhrase, pluie = Meteo.Actuel == Temps.Pluie;
            SousTitres.Effacer();
            Finir(enPleinePhrase && !pluie ? Fin.Vexe : aParle ? Fin.Ecoute : Fin.Parti);
            return;
        }
        if (Time.time < prochain) return;
        string p = suivante?.Invoke();
        if (p == null) { Finir(Fin.Ecoute); return; }
        aParle = true;
        float duree = SousTitres.Duree(p);
        SousTitres.Dire(nom, p, duree, transform);
        (finDePhrase, prochain) = (Time.time + duree, Time.time + duree + 1.5f + 3f * UnityEngine.Random.value);
    }

    // Il contourne la voiture s'il arrive de l'autre côté
    private bool Approcher()
    {
        Vector3 moi = voiture.transform.InverseTransformPoint(transform.position), but = Place;
        Vector3 place = voiture.transform.InverseTransformPoint(but);
        float bout = moi.z >= 0f ? 3f : -3f;
        if (moi.x > -0.9f) but = voiture.transform.TransformPoint(Mathf.Abs(moi.z) < 2.6f && moi.x > 0f ? new Vector3(1.9f, 0f, bout) : new Vector3(-1.7f, 0f, bout));
        Vector3 d = Vector3.ProjectOnPlane(but - transform.position, Vector3.up);
        if (but == Place && d.magnitude < 0.3f) return true;
        Vector3 pas = moi.x < -0.9f && Mathf.Abs(moi.z - place.z) < 1.2f ? d : Evitement.Chercher(transform, d, ref cote, Mathf.Min(1.2f, d.magnitude));
        corps.FaceVers = Vector3.zero;
        corps.Avancer(pas, d.magnitude > 5f ? 2f : 1.4f, pas);
        return false;
    }
}
