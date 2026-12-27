/// <summary>
/// Un hasard qui ne change pas : même partie, même question, même réponse. Attendre, recharger ou avancer l'heure ne permet donc pas de retirer au sort.
/// </summary>
public static class Hasard
{
    /// <summary>Entre 0 et 1. sujet : qui demande (« meteo », « vie »...), a et b : le jour, l'heure, le numéro...</summary>
    public static float De(string sujet, long a, long b = 0)
    {
        unchecked
        {
            ulong h = 1469598103934665603UL ^ (uint)EtatTelephone.Actuel.graine;
            foreach (char c in sujet) h = (h ^ c) * 1099511628211UL;
            h = (h ^ (ulong)a) * 1099511628211UL;
            h = (h ^ (ulong)b) * 1099511628211UL;
            // Mélange final : deux jours voisins ne se ressemblent pas
            h ^= h >> 33; h *= 0xff51afd7ed558ccdUL; h ^= h >> 33; h *= 0xc4ceb9fe1a85ec53UL; h ^= h >> 33;
            return (h >> 40) / (float)(1 << 24);
        }
    }

    public static int Entier(string sujet, int nombre, long a, long b = 0) => nombre <= 0 ? 0 : System.Math.Min(nombre - 1, (int)(De(sujet, a, b) * nombre));
}
