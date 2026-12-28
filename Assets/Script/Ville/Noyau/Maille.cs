using System;
using System.Collections.Generic;

namespace TunisNoir.Ville
{
    /// <summary>Un maillage en chiffres, sans Unity : positions locales au carré de 100 m, matière et teinte par sommet.</summary>
    public class Maille
    {
        public readonly List<float> p = new List<float>(), n = new List<float>(), uv = new List<float>();
        /// <summary>x : numéro de matière dans la pile de textures ; y : teinte de la palette, 255 si la matière garde sa couleur.</summary>
        public readonly List<byte> matiere = new List<byte>();
        /// <summary>R coulures, G humidité, B usure des arêtes, A propre à la matière.</summary>
        public readonly List<byte> couleur = new List<byte>();
        public readonly List<int> tri = new List<int>();
        public int Sommets => p.Count / 3; public int Triangles => tri.Count / 3;

        public int S(double x, double y, double z, double nx, double ny, double nz, double u, double v, int mat, int teinte, double r = 0, double g = 0, double b = 0, double a = 0)
        {
            p.Add((float)x); p.Add((float)y); p.Add((float)z); double l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-9) { ny = 1; l = 1; } n.Add((float)(nx / l)); n.Add((float)(ny / l)); n.Add((float)(nz / l)); uv.Add((float)u); uv.Add((float)v);
            matiere.Add((byte)mat); matiere.Add((byte)teinte); couleur.Add(B(r)); couleur.Add(B(g)); couleur.Add(B(b)); couleur.Add(B(a)); return Sommets - 1;
        }
        private static byte B(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));
        /// <summary>Les sommets dans le sens des aiguilles, vus de devant : la convention de Unity.</summary>
        public void T(int a, int b, int c) { if (a == b || b == c || a == c) return; tri.Add(a); tri.Add(b); tri.Add(c); }
        public void Q(int a, int b, int c, int d) { T(a, b, c); T(a, c, d); }
        /// <summary>Un triangle dont l'ordre est choisi pour regarder du côté de cette normale.</summary>
        public void TVers(int a, int b, int c, double nx, double ny, double nz)
        {
            double ux = p[b * 3] - p[a * 3], uy = p[b * 3 + 1] - p[a * 3 + 1], uz = p[b * 3 + 2] - p[a * 3 + 2], vx = p[c * 3] - p[a * 3], vy = p[c * 3 + 1] - p[a * 3 + 1], vz = p[c * 3 + 2] - p[a * 3 + 2];
            double k = (uy * vz - uz * vy) * nx + (uz * vx - ux * vz) * ny + (ux * vy - uy * vx) * nz; if (k >= 0) T(a, b, c); else T(a, c, b);
        }
        /// <summary>Un sommet entre a et b, posé exactement là où est le sommet k.</summary>
        public int Entre(int a, int b, double s, int k)
        {
            for (int i = 0; i < 3; i++) { p.Add(p[k * 3 + i]); n.Add((float)(n[a * 3 + i] * (1 - s) + n[b * 3 + i] * s)); } for (int i = 0; i < 2; i++) { uv.Add((float)(uv[a * 2 + i] * (1 - s) + uv[b * 2 + i] * s)); matiere.Add(matiere[a * 2 + i]); } for (int i = 0; i < 4; i++) couleur.Add((byte)Math.Round(couleur[a * 4 + i] * (1 - s) + couleur[b * 4 + i] * s)); return Sommets - 1;
        }
        public void Ajouter(Maille m) { int d = Sommets; p.AddRange(m.p); n.AddRange(m.n); uv.AddRange(m.uv); matiere.AddRange(m.matiere); couleur.AddRange(m.couleur); foreach (int i in m.tri) tri.Add(i + d); }
    }

    /// <summary>L'ordre des matières dans la pile de textures. On ajoute à la fin, on ne change jamais un numéro.</summary>
    public static class Matieres
    {
        public const int Lisse = 0, Taloche = 1, Projete = 2, Chaux = 3, Brique = 4, Ciment = 5, Pierre = 6, Carreaux = 7, Beton = 8, ToitGris = 9, ToitRouge = 10, ToitArgent = 11, ToitCarreaux = 12, Tole = 13, Moellons = 14, Moulure = 15, Canisse = 16, Alu = 17, Volet = 18, Bois = 19, Metal = 20, MetalSombre = 21, Plastique = 22, PlastiqueNoir = 23, AluSombre = 24, BoisVolet = 25, BoisFonce = 26, BoisClair = 27, Citerne = 28, Panneau = 29, Lampe = 30, Tuiles = 31;
        public const int Bitume = 0, BitumeVieux = 1, Trottoir = 2, Pave = 3, Dalle = 4, Terre = 5, Sable = 6, Herbe = 7, Marais = 8, CimentSol = 9, Rail = 10, Roche = 11, Bordure = 12, SableMouille = 13;
        public const int SansTeinte = 255;
        public static int Enduit(string e) => e switch { "taloche" => Taloche, "projete" => Projete, "chaux" => Chaux, "brique" => Brique, "ciment" => Ciment, _ => Lisse };
        public static int Toit(string t) => t switch { "rouge" => ToitRouge, "argent" => ToitArgent, "carreaux" => ToitCarreaux, "tole" => Tole, _ => ToitGris };
    }
}

namespace TunisNoir.Ville
{
    /// <summary>Comment un sommet reçoit sa couleur : 0 à 127, un mur de la palette ; 128 à 200, une menuiserie ; sinon, un de ces codes.</summary>
    public static class CodesTeinte { public const int VitreLoin = 250, GardeLoin = 251, FacadeLoin = 252, MenuiserieDeLObjet = 253, MurDeLObjet = 254, Aucune = 255; }
}
