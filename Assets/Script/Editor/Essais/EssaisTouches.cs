using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>La liste des touches de développement. Ne cite pas sa classe : quand elle sera supprimée, cet essai le dira et ne cassera rien.</summary>
public static class EssaisTouches
{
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
