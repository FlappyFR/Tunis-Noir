using UnityEngine;

/// <summary>La lampe (docs/TELEPHONE.md, partie 12). L'allumer ferme l'écran : on a besoin de voir devant soi.</summary>
public sealed class ApplicationLampe : ApplicationTelephone
{
    protected override void Installee() => Telephone.Lampe.Change += Redessiner;
    public override void Retirer() { if (Telephone != null && Telephone.Lampe != null) Telephone.Lampe.Change -= Redessiner; }

    protected override void Accueil(PageTelephone p)
    {
        bool allumee = Telephone.Lampe.Allumee;
        p.Titre("Lampe");
        const float C = 300f;
        float x = (PageTelephone.L - C) * 0.5f, y = 330f;
        var rond = PageTelephone.Forme(p.Contenu, x, y, C, C, allumee ? new Color(1f, 0.95f, 0.78f) : ThemeTelephone.Carte, ThemeTelephone.Arrondi(149), "Bouton");
        PageTelephone.Icone(rond.transform, allumee ? "f00b" : "f00a", 0f, 0f, C, 150, allumee ? ThemeTelephone.Hexa(0x2A2620) : ThemeTelephone.TexteDoux);
        p.Toucher(rond.rectTransform, () => Telephone.BasculerLaLampe(), 149);
        PageTelephone.Ecrire(p.Contenu, allumee ? "Allumée" : "Éteinte", 0f, y + C + 40f, PageTelephone.L, 50f, 38, ThemeTelephone.Texte, 2, TextAnchor.UpperCenter);
        p.Y = y + C + 120f;
        p.Paragraphe("Gardez F appuyé pour l'allumer ou l'éteindre, même téléphone dans la poche.\nÀ la manette : flèche droite.", 24, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperCenter);
    }
}
