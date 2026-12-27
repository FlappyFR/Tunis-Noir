using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Classe de base d'une application. Elle dessine ses pages, et c'est tout : elle ne lit aucune touche et ne parle jamais directement à une autre
/// (elle passe par Telephone). Une seule méthode est obligatoire : Accueil.
/// </summary>
public abstract class ApplicationTelephone
{
    public Telephone Telephone { get; private set; }
    public FicheApplication Fiche { get; private set; }
    /// <summary>L'application est à l'écran.</summary>
    public bool EstOuverte => Telephone != null && Telephone.Ouverte == this;
    /// <summary>Nombre affiché sur l'icône. 0 = rien.</summary>
    public virtual int Pastille => 0;
    /// <summary>La page sous les yeux du joueur.</summary>
    public PageTelephone Page => pages.Count > 0 ? pages[pages.Count - 1] : null;

    private readonly List<PageTelephone> pages = new List<PageTelephone>();

    internal void Installer(Telephone telephone, FicheApplication fiche)
    {
        (Telephone, Fiche) = (telephone, fiche);
        Installee();
    }

    // ------------------------------------------------------------------
    // À écrire dans chaque application
    // ------------------------------------------------------------------

    /// <summary>Dessine la première page.</summary>
    protected abstract void Accueil(PageTelephone p);
    /// <summary>Appelée une fois, au démarrage du jeu : s'abonner aux services.</summary>
    protected virtual void Installee() { }
    /// <summary>Appelée une fois, à la fin : se désabonner.</summary>
    public virtual void Retirer() { }
    protected virtual void Ouvre() { }
    /// <summary>Le joueur a touché une de ses notifications : aller droit à ce qu'elle montre.</summary>
    public virtual void OuvrirDepuisUneNotification(string argument) { }
    protected virtual void Ferme() { }
    /// <summary>Le joueur revient en arrière. Vrai : l'application s'en occupe elle-même.</summary>
    protected virtual bool SurRetour() => false;
    /// <summary>Le téléphone est rangé ou ressorti pendant que l'application reste ouverte (mettre un jeu en pause).</summary>
    public virtual void Pause(bool enPause) { }
    /// <summary>Appelée à chaque image, même fermée. Ne rien y faire de coûteux.</summary>
    public virtual void Vivre(float dt) { }
    /// <summary>Un partage venu d'une autre application (une photo, un lieu). Vrai si elle sait quoi en faire.</summary>
    public virtual bool Partager(PartageTelephone partage) => false;

    // ------------------------------------------------------------------
    // Pages
    // ------------------------------------------------------------------

    /// <summary>Ouvre une page par-dessus. Retour la referme.</summary>
    protected void Aller(Action<PageTelephone> dessin)
    {
        var p = new PageTelephone(Telephone.Ecran, dessin);
        pages.Add(p);
        if (EstOuverte) Telephone.Ecran.Montrer(p, 1);
    }

    /// <summary>Ferme la page du dessus. Faux s'il ne reste que la première.</summary>
    protected bool Revenir()
    {
        if (pages.Count <= 1) return false;
        var ancienne = Page;
        pages.RemoveAt(pages.Count - 1);
        if (EstOuverte) Telephone.Ecran.Montrer(Page, -1);
        ancienne.Detruire();
        return true;
    }

    /// <summary>Redessine la page affichée, au même endroit.</summary>
    public void Redessiner() { if (EstOuverte) Page?.Redessiner(); else Page?.Perimer(); }

    internal void PerimerLesPages() { foreach (var p in pages) p.Perimer(); }

    internal void Ouvrir(int sens = 1)
    {
        if (pages.Count == 0) pages.Add(new PageTelephone(Telephone.Ecran, Accueil));
        Ouvre();
        Telephone.Ecran.Montrer(Page, sens, true);
    }

    internal void Fermer()
    {
        Ferme();
        ToutDetruire();
    }

    internal bool Retour() => SurRetour() || Revenir();
    public void RevenirAuDebut() { while (Revenir()) { } }

    private void ToutDetruire()
    {
        foreach (var p in pages) p.Detruire();
        pages.Clear();
    }
}

/// <summary>Ce qu'une application donne à une autre, en passant par Telephone.</summary>
public class PartageTelephone
{
    /// <summary>« photo », « lieu », « contact »...</summary>
    public string sorte = "";
    public string texte = "";
    public string fichier = "";
    public Vector3 lieu;
    /// <summary>Une heure, une somme... -1 = rien.</summary>
    public double nombre = -1d;
}

/// <summary>Remplace une application dont l'écran n'existe pas encore.</summary>
public sealed class ApplicationAbsente : ApplicationTelephone
{
    protected override void Accueil(PageTelephone p)
    {
        p.Titre(Fiche != null ? Fiche.nom : "Application");
        p.Vide("e8b5", "Pas encore disponible.");
    }
}
