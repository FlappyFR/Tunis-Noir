using UnityEngine;

public enum GenreDeLampe { Ancien, Recent, Neon, Cafe, Enseigne }

/// <summary>Un modèle de lampe : sa couleur, sa force, sa portée, son horaire et sa particularité (docs/LUMIERE.md, partie 6).</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Lampe", fileName = "Lampadaire ancien", order = 41)]
public class FicheLampe : ScriptableObject
{
    public GenreDeLampe genre;
    [Tooltip("En kelvins. 0 : la teinte ci-dessous.")] public float kelvins = 2000f;
    public Color teinte = Color.white;
    [Tooltip("Pour la comparer aux autres : un lampadaire vaut 1.")] public float force = 1f;
    [Tooltip("Lumière d'Unity à pleine puissance.")] public float intensite = 26f;
    [Tooltip("En mètres.")] public float portee = 15f;
    [Tooltip("Angle du faisceau vers le bas. 0 : dans toutes les directions.")] [Range(0f, 170f)] public float ouverture = 130f;
    [Tooltip("Éclairage public : s'allume avec le soir, et ne dépend d'aucun immeuble.")] public bool publique = true;
    [Tooltip("Secondes réelles pour chauffer, du rose sombre à sa couleur.")] public float chauffe = 40f;
    [Tooltip("Tremblement d'un néon, de 0 à 1.")] [Range(0f, 0.5f)] public float tremble;
    [Tooltip("La télé ajoute du bleu.")] [Range(0f, 1f)] public float tele;
    [Tooltip("Heures d'ouverture d'un commerce.")] public Vector2 horaire = new Vector2(8f, 22f);
    [Tooltip("Ce que montre l'ampoule.")] public float eclat = 3f;
    [Tooltip("Son cône dans l'air, de 0 à 0,15.")] [Range(0f, 0.15f)] public float cone = 0.05f;

    public Color Couleur => kelvins > 0f ? Mathf.CorrelatedColorTemperatureToRGB(kelvins).gamma : teinte;

    public void Regler(GenreDeLampe g)
    {
        genre = g; int i = (int)g;
        kelvins = new[] { 2000f, 4000f, 5500f, 2700f, 0f }[i];
        portee = new[] { 15f, 18f, 8f, 8f, 6f }[i];
        force = new[] { 1f, 1.1f, 0.6f, 0.5f, 0.4f }[i];
        intensite = new[] { 26f, 30f, 7f, 5f, 3f }[i];
        ouverture = i < 2 ? 130f : 0f;
        publique = i < 2;
        chauffe = i == 0 ? 40f : 0f;
        tremble = i == 2 ? 0.12f : 0f;
        tele = i == 3 ? 0.35f : 0f;
        horaire = new[] { Vector2.zero, Vector2.zero, new Vector2(7f, 23f), new Vector2(6f, 0f), new Vector2(17f, 1f) }[i];
        cone = i == 0 ? 0.05f : 0f;
        if (i == 4) teinte = new Color(0.9f, 0.2f, 0.25f);
    }
}
