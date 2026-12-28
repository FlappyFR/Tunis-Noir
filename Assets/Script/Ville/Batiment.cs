using System.Collections.Generic;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>Un bâtiment de la ville, posé sur sa collision : son adresse, son état et ce qui s'y ouvre (docs/BATIMENTS.md, parties 14 et 15).</summary>
[DisallowMultipleComponent]
public class Batiment : MonoBehaviour
{
    private static readonly Dictionary<long, Batiment> parId = new Dictionary<long, Batiment>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parId.Clear();
    public BatimentDuCarre Donnees { get; private set; }
    public long Id => Donnees?.id ?? 0;
    public string Adresse => Donnees?.adresse ?? "";
    public string Quartier => Donnees?.quartier ?? "";
    /// <summary>Ce que c'est : « banque », « école », « immeuble »… (Usages.Genres).</summary>
    public string Genre => Donnees?.genre ?? "";
    /// <summary>maison, immeuble, entrepôt…</summary>
    public string Forme => Donnees?.forme ?? "";
    public FamilleLieu Famille => Usages.Famille(Genre);
    /// <summary>D'où vient Genre : la carte, l'équipe, ou supposé.</summary>
    public OrigineLieu Origine => Donnees?.origine ?? OrigineLieu.Suppose;
    /// <summary>Tous les lieux du bâtiment, le plus important d'abord. Vide pour un simple logement.</summary>
    public IReadOnlyList<string> Lieux => Donnees?.lieux ?? System.Array.Empty<string>();
    /// <summary>Le métier du rez-de-chaussée, ou rien.</summary>
    public string Metier => Donnees?.metier ?? "";
    /// <summary>ferme, rez-de-chaussee ou entier : aucun intérieur pendant la phase 1.</summary>
    public string Ouverture => Donnees?.ouverture ?? "ferme";
    public string Etat => Donnees?.etat ?? "habite";
    public static Batiment De(long id) => parId.TryGetValue(id, out var b) ? b : null;
    internal void Definir(BatimentDuCarre d) { Donnees = d; parId[d.id] = this; }
    private void OnDestroy() { if (Donnees != null && parId.TryGetValue(Donnees.id, out var b) && b == this) parId.Remove(Donnees.id); }
}
