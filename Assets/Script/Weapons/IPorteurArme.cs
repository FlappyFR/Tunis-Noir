using UnityEngine;

/// <summary>Quelqu'un qui porte une arme : le joueur (InventaireArmes) ou un PNJ (ArmePNJ). TenueArme place ses bras d'après ces informations.</summary>
public interface IPorteurArme
{
    InventaireArmes.ArmePortee EnMain { get; }
    /// <summary>Arme qu'on est en train de ranger ou de sortir (null sinon).</summary>
    InventaireArmes.ArmePortee EnMouvement { get; }
    InventaireArmes.EtapeChangement Etape { get; }
    float ProgressionEtape { get; }
    /// <summary>Debout et maître de ses gestes : ses bras peuvent viser.</summary>
    bool MaitreDeSesGestes { get; }
    /// <summary>Vitesse au sol (m/s) et direction de marche voulue.</summary>
    float Vitesse { get; }
    Vector3 Direction { get; }
    /// <summary>Il tient l'arme de la main gauche.</summary>
    bool MainGauche { get; }
    /// <summary>L'autre bras est blessé : il n'aide pas à tenir l'arme.</summary>
    bool UneSeuleMain { get; }
}
