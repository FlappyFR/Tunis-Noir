using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>La liste des touches de développement. Ne cite pas sa classe : quand elle sera supprimée, cet essai le dira et ne cassera rien.</summary>
public static class EssaisTouches
{
    // Les deux boutons du panneau F4 pour essayer les blessures
    [Essai("Touches", 541)]
    public static async Awaitable FaireVenirQuelquUn(Banc b)
    {
        await EssaisNotifications.Poche(b);
        var p = Object.FindAnyObjectByType<PanneauBlessures>(FindObjectsInactive.Include);
        var venir = typeof(PanneauBlessures).GetMethod("FaireVenir", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        b.Vrai("le panneau existe", p != null && venir != null);
        venir.Invoke(null, new object[] { false }); await b.Attendre(1f);
        var passant = GameObject.Find("Passant");
        b.Vrai("un passant, debout devant le joueur", passant != null && passant.GetComponent<CorpsPNJ>().Debout && Vector3.Distance(passant.transform.position, b.Pos) < 9f);
        Object.Destroy(passant);
        float vie = b.Sante.PointsDeVie;
        venir.Invoke(null, new object[] { true }); await b.Attendre(1f);
        var ennemi = GameObject.Find("Adversaire");
        await b.Jusqua(() => ennemi == null || ennemi.GetComponent<ArmePNJ>() is { EstSortie: true }, 5f); await b.Attendre(0.8f);
        b.Ecran("adversaire_du_panneau"); await b.Attendre(0.2f);
        await b.Jusqua(() => b.Sante.PointsDeVie < vie, 25f);
        b.Vrai("un adversaire sort son arme et tire", ennemi != null && ennemi.GetComponent<ArmePNJ>().EstSortie && b.Sante.PointsDeVie < vie, $"{vie:0} puis {b.Sante.PointsDeVie:0} points");
        Object.Destroy(ennemi); Affrontement.Oublier(); await b.Attendre(0.3f);
    }

    [Essai("Touches", 540)]
    public static async Awaitable ListeDesTouches(Banc b)
    {
        var o = GameObject.Find("Aide des touches (dev)");
        if (o == null) { b.Note("la liste des touches a été supprimée : rien à essayer"); return; }
        var texte = o.GetComponentInChildren<Text>();
        async Awaitable Voir(string titre, string contient, string photo)
        {
            await b.Jusqua(() => texte.text.Contains(">" + titre + "<"), 1.5f); await b.FinImage();
            b.Vrai(titre, texte.text.Contains(">" + titre + "<") && texte.text.Contains(contient), texte.text.Split('\n')[0]);
            if (photo != null) { b.Ecran(photo); await b.Attendre(0.25f); }
        }
        var t = await EssaisNotifications.Poche(b);
        await Voir("À pied", "Sprint", "touches_pied");
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        await Voir("Téléphone", "Retour arrière", "touches_telephone");
        t.Ouvrir("photos"); await b.Attendre(0.5f);
        if (t.Appareil.Actif) await Voir("Appareil photo", "Zoom", null); else b.Note("viseur non ouvert");
        t.RangerTout(true); await b.Attendre(0.8f);
        t.Appels.Recevoir(Repertoire.Trouver("slim")); await Voir("Appel entrant", "Refuser", null);
        t.Appels.Refuser(); await b.Jusqua(() => !t.Appels.EnCours, 4f);
        t.RangerTout(true); await b.Attendre(0.5f);
        await b.Armer(); await Voir("À pied, armé", "Recharger", "touches_arme");
        b.Inventaire.Choisir(0); await b.Attendre(0.8f);
        await EssaisVoiture.AuVolant(b); await Voir("En voiture", "Frein à main", "touches_voiture");
        await b.Taper(Key.F6); bool cache = o.GetComponent<CanvasGroup>().alpha == 0f;
        await b.Taper(Key.F6);
        b.Vrai("F6 la cache et la montre", cache && o.GetComponent<CanvasGroup>().alpha == 1f);
    }
}
