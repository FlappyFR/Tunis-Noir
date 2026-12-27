using UnityEngine;

/// <summary>Panneau de test du téléphone (touche F5). Un deuxième appui libère la souris et montre les boutons.</summary>
[DisallowMultipleComponent]
public class PanneauTelephone : PanneauBase
{
    protected override string Touche => "f5";

    protected override void Awake()
    {
        base.Awake();
        Ajouter("Téléphone", () => T == null ? "-" : T.Main.Actuelle + (T.Main.Pret ? ", prêt" : "") + (T.Refus != "" ? $" (refusé : {T.Refus})" : ""));
        Ajouter("Regard", () => T == null ? "-" : T.Main.LeveLesYeux ? "devant lui" : T.Ouvert ? "l'écran" : "libre");
        Ajouter("Calme depuis", () => float.IsInfinity(Affrontement.Calme) ? "toujours" : $"{Affrontement.Calme:0} s");
        Ajouter("Heure", () => HeureJeu.Texte);
        AjouterBouton("Sortir / ranger", () => { if (T == null) return; if (T.Ouvert) T.Ranger(); else T.Sortir(); });
        AjouterBouton("Une heure plus tard", () => HeureJeu.Avancer(1.0));
        Ajouter("Réseau", () => T == null ? "-" : T.Barres + " barres");
        AjouterBouton("Message : le garage", () => Messagerie.Envoyer(Messagerie.Trouver("rendez_vous_garage"), true));
        AjouterBouton("Message : avenue bloquée", () => Messagerie.Evenement("avenue bloquée", "l'avenue"));
        AjouterBouton("Slim appelle", () => T?.Appels.Recevoir(Repertoire.Trouver("slim")));
        Ajouter("Appel", () => T == null ? "-" : T.Appels.EnCours ? $"{T.Appels.Etape} ({T.Appels.Nom})" : "aucun");
        AjouterBouton("Une notification", () => T?.Notifications.Envoyer("reveil", "Essai", "Ceci est une notification d'essai"));
        AjouterBouton("Couper le réseau 1 h", () => Reseau.CouperReseau(null, 1.0));
        AjouterBouton("Rétablir le réseau", Reseau.Retablir);
        Ajouter("Argent", () => $"{Portefeuille.Court(Portefeuille.Especes)} en poche, {Portefeuille.Court(Portefeuille.Compte)} au compte");
        AjouterBouton("Donner 1 000 DT en espèces", () => Portefeuille.RecevoirDesEspeces(1000 * Portefeuille.Dinar));
        Ajouter("Temps", () => { var r = Climat.Maintenant; return $"{Climat.Nom(r.ciel)}, {r.temperature:0}°, vent {r.vent:0} km/h"; });
        AjouterBouton("Demain, un orage", () => Climat.Imposer(HeureJeu.Jour + 1, Ciel.Orage));
        AjouterBouton("Chut : un marchand", () => MessagerieChut.Ajouter());
        AjouterBouton("Chut : tous les canaux", () => { foreach (var c in CanauxDeChut.Fiches) CanauxDeChut.Inviter(c.cle); });
        AjouterBouton("Une facture de 90 DT", () => Portefeuille.Facturer("Garage", 90 * Portefeuille.Dinar, Portefeuille.Categorie.Garage, 3d));
    }

    private static Telephone T => Telephone.DuJoueur;
}
