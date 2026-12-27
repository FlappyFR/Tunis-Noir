using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce qu'une application a à dire au joueur. Sauvegardée jusqu'à ce qu'il la voie.</summary>
[Serializable]
public class Notification
{
    /// <summary>Clé de l'application (voir FicheApplication).</summary>
    public string application = "";
    /// <summary>Souvent le nom du contact.</summary>
    public string titre = "";
    public string texte = "";
    /// <summary>Ce que l'application doit ouvrir (un contact, une livraison). Rendu tel quel à OuvrirDepuisUneNotification.</summary>
    public string argument = "";
    public double quand;
}

/// <summary>
/// Les notifications (docs/TELEPHONE.md, partie 2) : vibration ou son, bandeau de 4 s, puis liste sur l'écran verrouillé.
/// Pendant un combat, elles attendent 10 s de calme. À partir de trois de suite, un seul bandeau les regroupe.
/// Les applications n'appellent qu'une chose : Telephone.Notifications.Envoyer.
/// </summary>
[DefaultExecutionOrder(-23)] // juste après Telephone
[DisallowMultipleComponent]
public class CentreNotifications : MonoBehaviour
{
    [Serializable] private class Donnees { public List<Notification> liste = new List<Notification>(); }
    private const string Cle = "notifications";
    private const int Maximum = 20;

    /// <summary>Pas encore vues, la plus récente en premier.</summary>
    public IReadOnlyList<Notification> EnAttente => donnees.liste;
    /// <summary>Celle du bandeau en ce moment, ou null. Plusieurs regroupées : la dernière.</summary>
    public Notification Bandeau { get; private set; }
    /// <summary>Combien le bandeau en regroupe.</summary>
    public int Regroupees { get; private set; }
    /// <summary>Reçues pendant un combat : elles attendent le calme.</summary>
    public int Retenues => file.Count;
    /// <summary>Nombre de bandeaux montrés (essais).</summary>
    public int Bandeaux { get; private set; }
    public event Action Change;

    private Donnees donnees = new Donnees();
    private readonly Queue<Notification> file = new Queue<Notification>();
    private Telephone telephone;
    private ReglagesTelephone R;
    private float finDuBandeau, prochainBandeau;
    private VueBandeau vue;

    internal void Preparer(Telephone t)
    {
        telephone = t;
        R = ReglagesTelephone.ParDefaut;
        EtatTelephone.AvantDEnregistrer += Ecrire;
        EtatTelephone.Charge += Relire;
        Relire();
    }

    private void OnDestroy() { EtatTelephone.AvantDEnregistrer -= Ecrire; EtatTelephone.Charge -= Relire; }

    private void Ecrire() => EtatTelephone.Actuel.Ecrire(Cle, donnees);
    private void Relire() { donnees = EtatTelephone.Actuel.Lire<Donnees>(Cle); file.Clear(); Bandeau = null; Change?.Invoke(); }

    /// <summary>Prévient le joueur. argument : ce que l'application ouvrira s'il touche la notification.</summary>
    public Notification Envoyer(string application, string titre, string texte, string argument = "")
    {
        var n = new Notification { application = application, titre = titre, texte = texte, argument = argument ?? "", quand = HeureJeu.Total };
        donnees.liste.Insert(0, n);
        while (donnees.liste.Count > Maximum) donnees.liste.RemoveAt(donnees.liste.Count - 1);
        file.Enqueue(n);
        Change?.Invoke();
        return n;
    }

    /// <summary>Le joueur l'a vue (il a ouvert l'application ou la conversation). argument vide : toutes celles de l'application.</summary>
    public void Oublier(string application, string argument = "")
    {
        int avant = donnees.liste.Count;
        donnees.liste.RemoveAll(n => n.application == application && (argument == "" || n.argument == argument));
        if (Bandeau != null && !donnees.liste.Contains(Bandeau)) Bandeau = null;
        if (donnees.liste.Count != avant) Change?.Invoke();
    }

    public void ToutEffacer() { donnees.liste.Clear(); file.Clear(); Bandeau = null; Change?.Invoke(); }

    public bool Calme => Affrontement.Calme >= R.calmeAvantBandeau;

    private void Update()
    {
        if (Bandeau != null && Time.time > finDuBandeau) Bandeau = null;
        if (file.Count > 0 && Calme && Time.time >= prochainBandeau)
        {
            int n = 0;
            Notification derniere = null;
            while (file.Count > 0) { var x = file.Dequeue(); if (donnees.liste.Contains(x)) { derniere = x; n++; } }
            if (derniere != null) Montrer(derniere, n);
        }
        if (vue == null && (Bandeau != null || telephone.Appels.EnCours)) vue = VueBandeau.Creer();
        if (vue != null) vue.Suivre(this, telephone);
    }

    private void Montrer(Notification n, int combien)
    {
        // D'autres arrivent pendant que le bandeau est là : il les compte, au lieu d'en montrer un nouveau
        Regroupees = Bandeau != null ? Regroupees + combien : combien;
        Bandeau = n;
        Bandeaux++;
        finDuBandeau = Time.time + R.dureeDuBandeau;
        prochainBandeau = Time.time + 0.6f;
        int mode = EtatTelephone.Actuel.reglages.mode;
        if (telephone.Ouvert) { if (mode == 0) telephone.HautParleur.Jouer(R.recu, 0.6f); return; }
        if (mode == 0) { telephone.HautParleur.Jouer(R.recu); telephone.HautParleur.SeFaireEntendre(); }
        else if (mode == 1) telephone.HautParleur.Vibrer(1);
        if (mode != 2) telephone.Main.SentirVibrer();
    }

    public Color Couleur(Notification n) => telephone.Trouver(n.application) is { } a ? a.Fiche.couleur : ThemeTelephone.Accent;
    public string Icone(Notification n) => telephone.Trouver(n.application) is { } a ? a.Fiche.icone : "e7f4";
    public string Nom(Notification n) => telephone.Trouver(n.application) is { } a ? a.Fiche.nom : "";
}
