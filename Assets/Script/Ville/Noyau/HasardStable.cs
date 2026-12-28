using System;
using System.Collections.Generic;

namespace TunisNoir.Ville
{
    /// <summary>
    /// Un tirage par décision, toujours le même (docs/BATIMENTS.md, partie 3) : identifiant du bâtiment, nom de la décision, version des règles.
    /// Changer les volets d'un immeuble ne change donc pas sa couleur, et l'ordre de génération n'a aucune importance.
    /// </summary>
    public static class HasardStable
    {
        public const int VersionDesRegles = 1;

        public static ulong Graine(long id, string decision, int version = VersionDesRegles)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                for (int i = 0; i < 8; i++) { h ^= (byte)(id >> (8 * i)); h *= 1099511628211UL; }
                foreach (char c in decision) { h ^= (byte)c; h *= 1099511628211UL; h ^= (byte)(c >> 8); h *= 1099511628211UL; }
                for (int i = 0; i < 4; i++) { h ^= (byte)(version >> (8 * i)); h *= 1099511628211UL; }
                return Melanger(h);
            }
        }
        private static ulong Melanger(ulong z) { unchecked { z += 0x9E3779B97F4A7C15UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); } }

        /// <summary>De 0 (compris) à 1 (exclu).</summary>
        public static double Tirage(long id, string decision) => (Graine(id, decision) >> 11) * (1.0 / (1UL << 53));
        public static double Entre(long id, string decision, double a, double b) => a + (b - a) * Tirage(id, decision);
        /// <summary>De a à b, tous deux possibles.</summary>
        public static int Entier(long id, string decision, int a, int b) => a + (int)(Tirage(id, decision) * (b - a + 1));
        public static bool Chance(long id, string decision, double p) => Tirage(id, decision) < p;

        /// <summary>Un indice, selon les poids. -1 si tous sont nuls.</summary>
        public static int Choix(long id, string decision, IList<double> poids)
        {
            double somme = 0; foreach (var p in poids) somme += Math.Max(0, p);
            if (somme <= 0) return -1;
            double t = Tirage(id, decision) * somme;
            for (int i = 0; i < poids.Count; i++) { t -= Math.Max(0, poids[i]); if (t < 0) return i; }
            for (int i = poids.Count - 1; i >= 0; i--) if (poids[i] > 0) return i;
            return -1;
        }

        /// <summary>Une cloche entre -1 et 1, plus souvent près de 0.</summary>
        public static double Cloche(long id, string decision) => Tirage(id, decision + "/a") + Tirage(id, decision + "/b") - 1;
    }
}
