using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Le compteur d'un immeuble (docs/LUMIERE.md, partie 9) : le joueur maintient E (triangle) une seconde, tout l'immeuble s'éteint, et rien d'autre. Un habitant descend le remettre après 20 à 60 s.
/// À poser sur le boîtier, l'avant vers celui qui s'en sert. Son vrai emplacement viendra avec la carte.
/// </summary>
[DisallowMultipleComponent]
public class CompteurElectrique : MonoBehaviour
{
    public const float Portee = 1.2f, Tenir = 1f;
    [Tooltip("La boîte de l'immeuble, en mètres, autour de « milieu ».")] public Vector3 taille = new Vector3(12f, 12f, 12f);
    [Tooltip("Le milieu de l'immeuble. Vide : le boîtier.")] public Transform milieu;
    [Tooltip("Ceux qui y habitent. Vide : personne ne descend.")] public List<PedestrianAI> habitants = new List<PedestrianAI>();
    [Tooltip("Un commerce : il ferme son rideau après 5 minutes de jeu sans courant.")] public bool commerce;

    public enum Etape { Normal, Attend, Descend, Remet, Ecoute, Garde, Remonte }
    public static readonly List<CompteurElectrique> Tous = new List<CompteurElectrique>();
    /// <summary>Coupé (vrai) ou remis (faux).</summary>
    public static event Action<CompteurElectrique, bool> Change;
    /// <summary>Le commerçant baisse son rideau. Aucun rideau n'existe encore.</summary>
    public static event Action<CompteurElectrique> RideauFerme;
    /// <summary>La troisième fois la même nuit, il appelle la police. Aucune police n'existe encore.</summary>
    public static event Action<CompteurElectrique, GameObject> PoliceAppelee;
    public static float Progression { get; private set; }
    /// <summary>Celui que le joueur a devant lui.</summary>
    public static CompteurElectrique Proche { get; private set; }
    public static string Message => Proche == null ? "" : Proche.Coupe ? "E (maintenir) : remettre le courant" : "E (maintenir) : couper le courant";
    private static InputAction touche;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { Tous.Clear(); Change = null; RideauFerme = null; PoliceAppelee = null; Progression = 0f; Proche = null; touche?.Dispose(); touche = null; }

    public bool Coupe { get; private set; }
    public Etape Actuelle { get; private set; }
    public int FoisCetteNuit { get; private set; }
    public PedestrianAI Descendu { get; private set; }
    /// <summary>Le délai tiré avant qu'il se mette en route, en secondes réelles.</summary>
    public float Delai { get; private set; }
    public Bounds Boite => new Bounds(milieu != null ? milieu.position : transform.position, taille);

    private float tenu, depuis; private bool relache = true, ferme; private int nuit = int.MinValue; private double coupeA; private Vector3 chezLui; private Light lampe;
    private static int Nuit => (int)Math.Floor((HeureJeu.Total - 12d) / 24d);
    private static readonly string[] rale = { "Encore ?", "C'est pas vrai… encore le compteur.", "Qui s'amuse avec le courant ?" };

    private void OnEnable()
    {
        Tous.Add(this);
        if (touche != null) return;
        touche = new InputAction("Compteur", InputActionType.Button); touche.AddBinding("<Keyboard>/e"); touche.AddBinding("<Gamepad>/buttonNorth"); touche.Enable();
    }
    private void OnDisable() { if (Proche == this) Proche = null; Tous.Remove(this); if (Coupe) Remettre(); Finir(); }

    private void Update()
    {
        if (nuit != Nuit) { nuit = Nuit; FoisCetteNuit = 0; }
        Manier();
        if (Coupe) { Eteindre(true); if (commerce && !ferme && HeureJeu.Total - coupeA > 5d / 60d) { ferme = true; RideauFerme?.Invoke(this); } }
        Habiter();
    }

    // ------------------------------------------------------------------
    // La main du joueur
    // ------------------------------------------------------------------

    private void Manier()
    {
        bool la = APortee(); if (la) Proche = this; else if (Proche == this) Proche = null;
        bool appuie = touche != null && touche.IsPressed();
        if (!appuie) { relache = true; if (tenu > 0f) tenu = Progression = 0f; return; }
        if (!relache || Proche != this) return;
        tenu += Time.deltaTime; Progression = Mathf.Clamp01(tenu / Tenir);
        if (tenu < Tenir) return;
        tenu = Progression = 0f; relache = false; Basculer(JoueurDansLaRue.Lire().racine.gameObject);
    }

    // L'action va à l'objet regardé : une porte, une arme ou une voiture proche passent avant
    private bool APortee()
    {
        var j = JoueurDansLaRue.Lire(); if (!j.existe || j.enVoiture) return false;
        Vector3 d = transform.position - j.racine.position; d.y = 0f;
        if (d.sqrMagnitude > Portee * Portee || Mathf.Abs(transform.position.y - j.racine.position.y - 1.3f) > 1.2f || Vector3.Angle(j.racine.forward, d) > 70f) return false;
        return !j.racine.TryGetComponent<GestionnaireEtats>(out var e) || e.Corps == null;
    }

    public void Basculer(GameObject auteur)
    {
        // Pendant une coupure de quartier, il ne fait plus rien
        if (Courant.Coupe(transform.position)) return;
        if (Coupe) { Remettre(); return; }
        Coupe = true; coupeA = HeureJeu.Total; ferme = false; FoisCetteNuit++; Eteindre(true);
        Change?.Invoke(this, true);
        if (Actuelle is Etape.Remet or Etape.Ecoute or Etape.Garde) { (Actuelle, depuis) = (Etape.Descend, Time.time); return; }
        habitants.RemoveAll(h => h == null || h.IsDead);
        if (habitants.Count == 0) return;
        Descendu = habitants[Hasard.Entier("compteur qui", habitants.Count, nuit, FoisCetteNuit)];
        Delai = Mathf.Lerp(20f, 60f, Hasard.De("compteur", nuit, FoisCetteNuit)) ; (Actuelle, depuis, chezLui) = (Etape.Attend, Time.time, Descendu.transform.position);
        SousTitres.Dire("", "Encore ?", 0f, transform);
    }

    private void Remettre() { Coupe = false; Eteindre(false); Change?.Invoke(this, false); }

    private void Eteindre(bool oui)
    {
        var b = Boite;
        foreach (var l in LampeVille.Toutes) if (l.fiche != null && !l.fiche.publique && b.Contains(l.transform.position)) l.SansCourant = oui;
    }

    // ------------------------------------------------------------------
    // Celui qui descend
    // ------------------------------------------------------------------

    private void Habiter()
    {
        var p = Descendu;
        if (Actuelle == Etape.Normal) return;
        if (p == null || p.IsDead || p.EstKO) { Finir(); return; }
        float t = Time.time - depuis; Vector3 devant = transform.position + transform.forward * 0.9f; devant.y = p.transform.position.y; Vector3 vers = transform.position - p.transform.position;
        switch (Actuelle)
        {
            case Etape.Attend: // dans le noir, il attend chez lui au lieu de flâner de l'autre côté de l'immeuble
                p.Aller(chezLui, 1.4f, 0.6f); if (t >= Delai) { Aller(Etape.Descend); Eclairer(true); } break;
            case Etape.Descend: // bloqué en route : il finit par y arriver, l'immeuble ne reste pas dans le noir
                if (p.Aller(devant, 1.4f, 0.8f, vers) || t > 60f) Aller(Etape.Remet); break;
            case Etape.Remet:
                p.Aller(p.transform.position, 0f, 1f, vers); if (t < 1.2f) break;
                if (Coupe) { Remettre(); SousTitres.Dire("", rale[Mathf.Min(FoisCetteNuit, 3) - 1], 0f, p.transform); }
                if (t > 4f) { Aller(FoisCetteNuit >= 3 ? Etape.Garde : FoisCetteNuit == 2 ? Etape.Ecoute : Etape.Remonte); if (Actuelle == Etape.Garde) PoliceAppelee?.Invoke(this, p.gameObject); }
                break;
            // Il regarde autour de lui, sans bouger
            case Etape.Ecoute or Etape.Garde:
                p.Aller(p.transform.position, 0f, 1f, Quaternion.Euler(0f, 60f * Mathf.Sin(Time.time * 0.6f), 0f) * transform.forward);
                if (t > (Actuelle == Etape.Ecoute ? 30f : 180f)) Aller(Etape.Remonte); break;
            case Etape.Remonte: if (p.Aller(chezLui, 1.4f, 0.6f) || t > 60f) Finir(); break;
        }
        if (lampe != null && lampe.enabled) lampe.transform.SetPositionAndRotation(p.transform.position + Vector3.up * 1.15f + p.transform.forward * 0.35f, Quaternion.LookRotation(p.transform.forward + Vector3.down * 0.25f));
    }
    private void Aller(Etape e) { Actuelle = e; depuis = Time.time; }
    private void Finir() { Actuelle = Etape.Normal; Descendu = null; Eclairer(false); }

    private void Eclairer(bool oui)
    {
        if (oui && !JourEtNuit.FaitNuit) return;
        if (lampe == null) { if (!oui) return; lampe = GestionnaireLampes.Prioritaire("Lampe de l'habitant", null); (lampe.type, lampe.range, lampe.spotAngle, lampe.intensity, lampe.color) = (LightType.Spot, 9f, 55f, 6f, new Color(1f, 0.95f, 0.85f)); }
        lampe.enabled = oui;
    }
    private void OnDestroy() { if (lampe != null) Destroy(lampe.gameObject); }
}
