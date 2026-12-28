using UnityEngine;

/// <summary>Les sons courts de la rue qui réagit (docs/LA_RUE_REAGIT.md). Un emplacement vide est muet. Fichier : Assets/Resources/Sons/Sons de rue.asset.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Sons de rue")]
public class SonsDeRue : ScriptableObject
{
    [Tooltip("Un doigt plié contre la vitre d'une voiture.")] public SonVarie toque = new SonVarie();

    private static SonsDeRue parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;
    public static SonsDeRue ParDefaut => parDefaut != null ? parDefaut : parDefaut = Resources.Load<SonsDeRue>("Sons/Sons de rue") is { } s ? s : CreateInstance<SonsDeRue>();
}
