using System;
using UnityEngine;

/// <summary>
/// Le souffle, de 0 à 100. Aucune jauge à l'écran : on l'entend et on le voit (respiration, épaules).
/// MoteurDeplacement dit ce que fait le corps ; les gestes (saut, escalade...) le dépensent d'un coup.
/// </summary>
[DisallowMultipleComponent]
public class Souffle : MonoBehaviour
{
    [Tooltip("Dépenses multipliées par ce nombre (gilet, corpulence, chaleur). 1 = normal.")]
    [Min(0f)] [SerializeField] private float multiplicateur = 1f;

    /// <summary>Souffle restant, de 0 à 100.</summary>
    public float Valeur { get; private set; } = 100f;
    /// <summary>Changement en cours, par seconde (donné par ce que fait le corps).</summary>
    public float ParSeconde { get; set; }
    /// <summary>La chaleur : dépenses, puis récupération, multipliées (voir CorpsMeteo). 1 et 1 = rien.</summary>
    public Vector2 Chaleur { get; set; } = Vector2.one;
    public float Multiplicateur { get => multiplicateur; set => multiplicateur = Mathf.Max(0f, value); }
    /// <summary>Tombé à 0 : plus de sprint avant d'être remonté à 30.</summary>
    public bool Epuise { get; private set; }
    public bool PeutSprinter => !Epuise && Valeur > 0f;
    /// <summary>Respiration audible, épaules qui se soulèvent.</summary>
    public bool EstBas => Valeur < Reglages.souffleBas;
    public bool EstTresBas => Valeur < Reglages.souffleTresBas;

    /// <summary>Le souffle passe sous le seuil « bas » (vrai) ou repasse au-dessus (faux).</summary>
    public event Action<bool> SouffleBas;

    private bool bas;
    private ReglagesDeplacement Reglages => ReglagesDeplacement.ParDefaut;

    /// <summary>Change le souffle d'un coup. Négatif = dépense (multipliée), positif = récupération.</summary>
    public void Changer(float montant)
    {
        montant *= montant < 0f ? multiplicateur * Chaleur.x : Chaleur.y;
        Valeur = Mathf.Clamp(Valeur + montant, 0f, 100f);
        if (Valeur <= 0f) Epuise = true;
        else if (Epuise && Valeur >= Reglages.souffleReprise) Epuise = false;
        if (bas == EstBas) return;
        bas = EstBas;
        SouffleBas?.Invoke(bas);
    }

    public void Remettre(float valeur)
    {
        Valeur = Mathf.Clamp(valeur, 0f, 100f);
        Epuise = Valeur <= 0f;
        bas = EstBas;
    }

    private void Update() => Changer(ParSeconde * Time.deltaTime);
}
