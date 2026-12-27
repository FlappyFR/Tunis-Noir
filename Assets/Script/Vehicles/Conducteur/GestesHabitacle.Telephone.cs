using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La main droite et le téléphone sur son support (docs/TELEPHONE.md, « En voiture ») : comme la radio, regard, main, contact, retour.
/// La première fois, il le sort de sa poche et le pose. Demandé par TelephoneAuVolant.
/// </summary>
public partial class GestesHabitacle
{
    private const string LeTelephone = "téléphone", LeReprend = "reprendre le téléphone";

    private SupportTelephone support;
    private readonly List<Action> aToucher = new List<Action>();
    private Func<bool> reste;
    private Vector2 touche = new Vector2(0.5f, 0.5f), doigt = new Vector2(0.5f, 0.5f);
    private bool appuie;
    private float recul, dernierToucher;
    private Vector3 decalage;
    private Quaternion dansLaMain;

    /// <summary>Le téléphone a disparu de la voiture sans qu'il l'ait rangé : un choc a interrompu le geste.</summary>
    public event Action TelephoneInterrompu;
    /// <summary>Son doigt est devant l'écran.</summary>
    public bool AuTelephone => mains[1].geste?.nom == LeTelephone && mains[1].touche && mains[1].etape == mains[1].geste.etapes.Length - 1;
    /// <summary>Un appui attend encore son doigt.</summary>
    public bool ToucheEnAttente => aToucher.Count > 0 && Faire(LeTelephone);
    /// <summary>Distance entre le bout de l'index et l'endroit touché, en mètres, bras trop court compris (essais).</summary>
    public float EcartDuDoigt { get; private set; }

    /// <summary>
    /// Touche l'écran : l'action part quand le doigt arrive. garde : tant que c'est vrai, la main reste devant l'écran.
    /// Faux si aucun geste n'est possible maintenant.
    /// </summary>
    public bool ToucherLeTelephone(SupportTelephone s, Func<bool> garde, Action action)
    {
        if (s == null || !Possible || Faire(LeReprend)) return false;
        (support, reste) = (s, garde);
        aToucher.Add(action);
        if (Faire(LeTelephone)) return true;
        var etapes = new List<Etape>();
        if (!s.Pose)
        {
            etapes.Add(new Etape
            {
                cible = "poche", aller = 0.26f, ecart = 0.05f, detour = new Vector3(0.2f, 1f, 0f), prise = Poche,
                contact = () => { s.Montrer(Coque()); MemoriserLaPrise(); }, reste = t => t < 0.1f,
            });
            etapes.Add(new Etape
            {
                cible = "support", aller = 0.42f, ecart = 0.07f, detour = new Vector3(-0.1f, 1f, -0.5f), buste = new Vector3(9f, -5f, 6f), yeux = () => s.Place.position,
                prise = TenirLeTelephone, contact = () => { s.Poser(); e.SonDeBouton(h.Point(ContactVehicule.SupportTelephone)); }, reste = t => t < 0.07f,
            });
        }
        etapes.Add(new Etape
        {
            cible = "écran du téléphone", aller = s.Pose ? 0.30f : 0.16f, ecart = 0.03f, buste = new Vector3(9f, -5f, 6f), yeux = () => s.Place.position,
            prise = SurLEcran, trajet = _ => (doigt, recul) = (touche, 0f), contact = Appuyer,
            reste = t =>
            {
                regard.Accompagner(s.Place.position, 0.12f);
                float dt = Time.deltaTime;
                bool presse = appuie || aToucher.Count > 0 || t < 0.06f;
                doigt = Vector2.Lerp(doigt, touche, 1f - Mathf.Exp(-dt / 0.045f));
                recul = Mathf.MoveTowards(recul, presse ? 0f : 1f, dt / 0.07f);
                if (aToucher.Count > 0 && recul <= 0.05f && (doigt - touche).sqrMagnitude < 0.0036f) Appuyer();
                return presse || reste != null && reste() || Time.time - dernierToucher < 0.45f;
            },
        });
        Demander(new Geste { nom = LeTelephone, main = 1, etapes = etapes.ToArray(), utile = () => aToucher.Count > 0, interrompu = Abandonner });
        return true;
    }

    private void Appuyer()
    {
        dernierToucher = Time.time;
        var faire = aToucher.ToArray();
        aToucher.Clear();
        foreach (var a in faire) a();
    }

    /// <summary>Où il touche l'écran (0 à 1, depuis le coin en bas à gauche), et s'il garde le doigt dessus.</summary>
    public void ViserLeTelephone(Vector2 endroit, bool presse) => (touche, appuie) = (endroit, presse);

    /// <summary>Il l'abandonne : plus aucun appui n'est attendu.</summary>
    public void LaisserLeTelephone() { aToucher.Clear(); reste = null; appuie = false; }

    // Un choc : ce qu'il tenait retombe sur ses genoux, il le remettra plus tard
    private void Abandonner()
    {
        LaisserLeTelephone();
        if (support != null && !support.Pose) support.Retirer();
        TelephoneInterrompu?.Invoke();
    }

    /// <summary>Avant de descendre, il le remet dans sa poche.</summary>
    private void ReprendreLeTelephone()
    {
        if (support == null || !support.Pose || Faire(LeReprend)) return;
        LaisserLeTelephone();
        var s = support;
        Demander(new Geste
        {
            nom = LeReprend, main = 1, enVirage = true, interrompu = s.Retirer,
            etapes = new[]
            {
                new Etape { cible = "support", aller = 0.24f, ecart = 0.04f, detour = new Vector3(0f, 1f, -0.5f), buste = new Vector3(9f, -5f, 6f), yeux = () => s.Place.position, prise = TenirLeTelephone, contact = () => { MemoriserLaPrise(); s.Prendre(); }, reste = t => t < 0.05f },
                new Etape { cible = "poche", aller = 0.30f, ecart = 0.05f, detour = new Vector3(0.2f, 1f, 0f), prise = Poche, contact = s.Retirer },
            },
        });
    }

    /// <summary>Il va attendre là : point mort, frein à main, contact coupé. Faux s'il était déjà coupé.</summary>
    public bool CouperLeMoteur()
    {
        Connaitre();
        if (!Possible || !h.Conduite.MoteurAllume || contactAFaire) return false;
        Demander(new Geste { nom = Repos, main = 1, enVirage = true, deuxMains = true, etapes = SeGarer() });
        return true;
    }
    private const string Repos = "couper le moteur";
    public bool CoupeLeMoteur => Faire(Repos);

    private static Color Coque() => Telephone.DuJoueur != null ? Telephone.DuJoueur.Main.Coque : Color.black;

    // Sa poche droite, assis : la main à plat contre la hanche, doigts vers l'avant
    private Prise Poche()
    {
        var j = corps.Corps.Jambes[1];
        Vector3 a = corps.Local(j.haut.position), axe = (corps.Local(j.milieu.position) - a).normalized;
        return Prise.Sur(1, a + axe * 0.10f + new Vector3(0.075f, 0.055f, 0f), new Vector3(-0.75f, -0.65f, 0f), axe + new Vector3(-0.15f, 0f, 0f), 0.03f, 0.075f, Doigts.Pommeau);
    }

    // Par le bas : le pouce devant l'écran, l'index derrière
    private Prise TenirLeTelephone()
    {
        var p = support.Place;
        return Pincer(1, p.position + p.rotation * new Vector3(-0.012f, -0.066f, 0f), p.rotation * new Vector3(0.45f, 0.62f, 0.45f), p.rotation * new Vector3(-0.35f, 0.35f, -0.85f));
    }

    private Prise SurLEcran()
    {
        var p = support.Place;
        return Toucher(1, 1, support.PointDeLEcran(doigt, 0.004f + 0.022f * recul), p.rotation * new Vector3(0.08f, 0.10f, 1f), new Vector3(-0.72f, 0.65f, 0.1f), Doigts.Index);
    }

    // Place du téléphone par rapport à la main : exactement celle qui le met sur le support à l'arrivée
    private void MemoriserLaPrise()
    {
        var m = TenirLeTelephone();
        var p = support.Place;
        decalage = Quaternion.Inverse(m.rotation) * (p.position - m.poignet);
        dansLaMain = Quaternion.Inverse(m.rotation) * p.rotation;
    }

    /// <summary>Quand le corps est à sa place : le téléphone tenu suit la main (appelé par TelephoneAuVolant).</summary>
    internal void SuivreLaMain()
    {
        if (aToucher.Count > 0 && !Faire(LeTelephone)) Abandonner(); // un choc a tout vidé avant qu'il commence
        if (support == null || corps.Voiture == null || support.Telephone == null || support.Pose) { Ecart(); return; }
        var b = corps.Corps.Bras[1].bas;
        Quaternion main = b.rotation * corps.Corps.Doigts[1].Repere;
        support.Tenir(b.position + main * decalage, main * dansLaMain);
    }

    private void Ecart() => EcartDuDoigt = AuTelephone ? corps.Mains[1].Manque : 0f;
}
