using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>DEPLACEMENT.md, étape 4 : règles de priorité, avec de faux états.</summary>
public static class EssaisEtats
{
    private const string G = "Etats";

    private static Etat Faux(string nom, int priorite, float duree, System.Action<bool> fin = null) =>
        new Etat(nom, priorite) { Duree = duree, FinAutomatique = true, Fin = fin };

    [Essai(G, 40)]
    public static async Awaitable Priorite(Banc b)
    {
        await b.Placer(Vector3.zero);
        var g = b.Etats;
        int finsGeste = 0; bool interrompu = false;
        var geste = Faux("Geste d'essai", Priorites.Geste, 1f, i => { finsGeste++; interrompu = i; });
        geste.PiloteLeCorps = geste.PrendLeHaut = true;
        geste.DelaiDuHaut = 0.15f;

        b.Vrai("un geste est accepté à l'arrêt", g.Demander(geste) && g.Corps == geste);
        b.Vrai("il prend les bras et le corps", !g.HautLibre && b.Moteur.Pilote);
        b.Vrai("priorité plus basse refusée", !g.Demander(Faux("Pivot", Priorites.Pivot, 1f)));
        b.Vrai("priorité égale refusée", !g.Demander(Faux("Autre geste", Priorites.Geste, 1f)));
        b.Appuyer(Key.W); await b.Attendre(0.4f);
        b.Vrai("les ordres de marche sont ignorés", b.Pos.magnitude < 0.05f && g.Corps == geste);
        await b.Attendre(0.35f);
        b.Vrai("le joueur reprend la main dans les 30 derniers pour cent", g.Corps == null && b.Moteur.Allure == Allure.Trot, g.Nom);
        b.Vrai("nettoyé une seule fois, sans interruption", finsGeste == 1 && !interrompu && !b.Moteur.Pilote);
        b.Vrai("bras pris encore 0,15 s", !g.HautLibre);
        await b.Attendre(0.17f);
        b.Vrai("puis libres", g.HautLibre);

        // Priorité plus haute : interruption immédiate, et l'état interrompu nettoie derrière lui
        await b.Placer(Vector3.zero);
        finsGeste = 0;
        g.Demander(geste);
        var choc = Faux("Choc", Priorites.Choc, 0.5f);
        b.Vrai("un choc interrompt un geste", g.Demander(choc) && g.Corps == choc && finsGeste == 1 && interrompu);
        b.Vrai("le choc ne pilote pas : le corps est rendu", !b.Moteur.Pilote);
        await b.Attendre(0.55f);
        b.Vrai("il se termine tout seul", g.Corps == null);

        // Mémoire de 0,15 s
        g.Demander(choc);
        await b.Attendre(0.4f);
        b.Vrai("refusé pendant le choc", !g.Demander(geste, true) && g.EnMemoire == geste);
        await b.Attendre(0.13f);
        b.Vrai("puis lancé tout seul moins de 0,15 s après", g.Corps == geste);
        g.ToutArreter();
        g.Demander(choc);
        g.Demander(geste, true);
        await b.Attendre(0.6f);
        b.Vrai("oublié après 0,15 s", g.Corps == null && g.EnMemoire == null);

        // Le fond : marcher arrête un pivot ; en l'air, une condition peut refuser
        var pivot = Faux("Pivot d'essai", Priorites.Pivot, 1f);
        b.Vrai("pivot accepté à l'arrêt", g.Demander(pivot));
        b.Appuyer(Key.W); await b.Image(4);
        b.Vrai("se retourner et marcher : le pivot s'arrête, il part", g.Corps == null && b.Moteur.VitesseSol > 0.1f);
        b.Vrai("pivot refusé en marchant", !g.Demander(pivot));
        b.ToutRelacher();

        // Blocage : au-delà du double de la durée, retour à immobile avec une alerte
        await b.Placer(Vector3.zero);
        int alertes = g.Alertes;
        var bloque = new Etat("État bloqué exprès (essai)", Priorites.Geste) { Duree = 0.2f, PiloteLeCorps = true };
        g.Demander(bloque);
        await b.Attendre(0.6f);
        b.Vrai("un état bloqué est arrêté", g.Corps == null && !b.Moteur.Pilote && g.Alertes == alertes + 1);
    }

    [Essai(G, 41)]
    public static async Awaitable SprintEtVisee(Banc b)
    {
        await b.Armer();
        b.Appuyer(Key.W, Key.LeftShift); await b.Attendre(0.8f);
        b.Vrai("il sprinte", b.Joueur.IsSprinting);
        b.ClicDroit(true); await b.Attendre(0.35f);
        b.Vrai("viser en sprintant : le sprint s'arrête, l'arme se lève", !b.Joueur.IsSprinting && b.Posture.Actuelle == Posture.EnVisee);
        await b.Attendre(0.4f);
        b.Egal("marche en visée avec le Glock", b.Moteur.VitesseSol, 0.88f, 0.01f);
        b.Relacher(Key.LeftShift); await b.Image(3); b.Appuyer(Key.LeftShift); await b.Image(3);
        b.Vrai("sprinter en visant : l'arme passe au repos", b.Posture.Actuelle == Posture.AuRepos);
        await b.Attendre(0.6f);
        b.Vrai("puis il sprinte", b.Moteur.Allure == Allure.Sprint && b.Moteur.VitesseSol > 6f);
        b.ToutRelacher();

        // Un geste qui prend les bras annule la recharge ; un changement d'arme attend la fin
        await b.Placer(Vector3.zero);
        b.Arme.Etat.balles = 3;
        await b.Taper(Key.R); await b.Attendre(0.3f);
        b.Vrai("recharge en cours", b.Arme.EnRecharge);
        var geste = Faux("Geste avec les bras", Priorites.Geste, 0.6f); geste.PrendLeHaut = true; geste.DelaiDuHaut = 0.15f;
        b.Etats.Demander(geste); await b.Image(2);
        b.Vrai("la recharge est annulée", !b.Arme.EnRecharge);
        await b.Taper(Key.Digit1); await b.Image(3);
        b.Vrai("changement d'arme en attente", b.Inventaire.CaseEnMain != 0);
        await b.Attendre(1.2f);
        b.Vrai("fait après le geste", b.Inventaire.CaseEnMain == 0);
        await b.Taper(Key.Digit2); await b.Attendre(1.2f);
        // Tir pendant une roulade : il part 0,15 s après la fin
        double avant = b.Arme.DernierTir.moment;
        b.Etats.Demander(geste);
        await b.Attendre(0.2f); // trop tôt : oublié
        b.ClicGauche(true); await b.Image(2); b.ClicGauche(false);
        await b.Attendre(1f);
        b.Vrai("clic trop tôt dans le geste : oublié", b.Arme.DernierTir.moment == avant);
        b.Etats.Demander(geste);
        await b.Attendre(0.5f);
        b.ClicGauche(true); await b.Image(2); b.ClicGauche(false);
        await b.Attendre(0.05f);
        b.Vrai("clic pendant le geste : pas encore de tir", b.Arme.DernierTir.moment == avant && !b.Arme.TirEnAttente);
        await b.Attendre(0.5f);
        b.Vrai("le tir part après", b.Arme.DernierTir.moment > avant);
    }
}
