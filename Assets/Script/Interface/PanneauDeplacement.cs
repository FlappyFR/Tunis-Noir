using UnityEngine;

/// <summary>
/// Panneau de test du déplacement (touche F2) : état et priorité, allure, vitesse, pente, souffle...
/// Un deuxième appui libère la souris et montre les interrupteurs (couper chaque IK séparément) ; un troisième ferme le panneau.
/// Les autres systèmes ajoutent leurs lignes avec Ajouter et leurs interrupteurs avec AjouterInterrupteur.
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
[DisallowMultipleComponent]
public class PanneauDeplacement : PanneauBase
{
    protected override string Touche => "f2";

    protected override void Awake()
    {
        base.Awake();
        var moteur = GetComponent<ThirdPersonController>().Moteur;
        var etats = GetComponent<GestionnaireEtats>();
        Ajouter("État", () => $"{etats.Nom}, priorité {etats.Priorite}" + (etats.Corps != null && etats.Corps.Duree > 0f ? $", {etats.Corps.Progression * 100f:0} %" : "") + (etats.HautLibre ? "" : ", bras pris"));
        Ajouter("Allure", () => $"{moteur.Allure}, {moteur.VitesseSol:0.00} m/s, visée {moteur.VitesseCible:0.00}, rotation {moteur.Rotation:0}°/s, incliné {moteur.Inclinaison:0.0}°");
        Ajouter("Sol", () => moteur.AuSol ? $"pente {moteur.Pente:0}°{(moteur.SurEscalier ? ", escalier" : "")}{(moteur.Glisse ? ", glisse" : "")}" : $"en l'air, {moteur.VitesseVerticale:0.0} m/s");
        var detecteur = GetComponent<DetecteurObstacle>();
        if (detecteur != null) Ajouter("Obstacle", () => (detecteur.Dernier.trouve ? $"haut de {detecteur.Dernier.hauteur:0.00} m, épais de {detecteur.Dernier.epaisseur:0.00} m, place {(detecteur.Dernier.debout ? "debout" : detecteur.Dernier.accroupi ? "accroupi" : "aucune")}" : "aucun")
            + (detecteur.DernierVide.trouve ? $" ; vide de {detecteur.DernierVide.vide:0.0} m devant" : ""));
        Ajouter("Souffle", () => $"{moteur.Souffle.Valeur:0}{(moteur.Souffle.Epuise ? " (épuisé)" : "")}");
        Ajouter("Alertes", () => etats.Alertes.ToString());
        var corps = GetComponent<AnimationCorps>();
        if (corps == null) return;
        var pieds = GetComponent<PiedsIK>();
        var poids = GetComponent<PoidsIK>();
        var foulee = GetComponent<Foulee>();
        var prevision = GetComponent<PrevisionPieds>();
        Ajouter("Pas", () => corps.GesteEnCours != null ? $"geste {corps.GesteEnCours}, {corps.TempsDuGeste:0.00} / {corps.DureeDuGeste:0.00} s"
            : corps.Transition != null ? corps.Transition.ToString() : $"rythme {corps.Rythme:0.00}, foulée {corps.Foulee:0.00}, phase {corps.Phase:0.00}");
        Ajouter("Pieds", () => $"gauche {(pieds.Pieds[0].pose ? "posé" : "levé")} ({pieds.Pieds[0].ecart.magnitude * 100f:0.0} cm), droit {(pieds.Pieds[1].pose ? "posé" : "levé")} ({pieds.Pieds[1].ecart.magnitude * 100f:0.0} cm), bassin {pieds.Bassin * 100f:0} cm");
        Ajouter("Poids d'IK", () => $"pieds {poids.Actuel.pieds:0.00}, regard {poids.Actuel.regard:0.00}, mains {poids.Actuel.mainsDecor:0.00}, arme {poids.Actuel.mainArme:0.00}");
        foreach (var e in corps.Catalogue.entrees)
        {
            if (e.actuel.clip == null || e.autre.clip == null) continue;
            var geste = e.geste;
            var nouvelle = e.actuel.clip;
            AjouterInterrupteur($"Autre animation : {geste}", () => corps.Catalogue.De(geste)?.clip != nouvelle, v => corps.Catalogue.Echanger(geste));
        }
        var regard = GetComponent<Regard>();
        var pivot = GetComponent<PivotSurPlace>();
        Ajouter("Regard", () => $"caméra à {regard.Angle:0}° : yeux {regard.Yeux:0}°, tête {regard.Tete:0}°, torse {regard.Torse:0}°, cible {regard.Priorite}{(regard.CoupDOeil ? ", coup d'œil" : "")}{(pivot.EnCours ? $", pivot de {pivot.AngleVise:0}°" : "")}");
        AjouterInterrupteur("Regard qui suit la caméra", () => regard.enabled, v => regard.enabled = v);
        AjouterInterrupteur("Pivot sur place", () => pivot.enabled, v => pivot.enabled = v);
        AjouterInterrupteur("IK des pieds", () => pieds.enabled, v => pieds.enabled = v);
        AjouterInterrupteur("Pieds verrouillés au sol", () => pieds.verrouiller, v => pieds.verrouiller = v);
        AjouterInterrupteur("Foulée adaptée à la vitesse", () => foulee.enabled, v => foulee.enabled = v);
        AjouterInterrupteur("Prévision des pas", () => prevision.enabled, v => prevision.enabled = v);
    }
}
