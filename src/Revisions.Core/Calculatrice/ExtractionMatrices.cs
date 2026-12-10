using System.Text.RegularExpressions;

namespace Revisions.Core.Calculatrice;

/// <summary>
/// Retrouve les matrices écrites dans un énoncé (Markdown + LaTeX) pour les charger dans la calculatrice :
/// « $A = \begin{pmatrix} 1 &amp; 2 \\ 3 &amp; 4 \end{pmatrix}$ » donne la matrice A (2×2).
/// Toutes les tailles sont acceptées (2×3, 3×4, 4×4…). Une matrice dont une case n'est pas un nombre exact
/// (« x », « a_{12} »…) est ignorée : elle ne sert à rien dans la calculatrice.
/// </summary>
public static partial class ExtractionMatrices
{
    /// <summary>Taille maximale retenue (au-delà, ce n'est plus un calcul de cours).</summary>
    public const int TailleMax = 10;

    /// <summary>
    /// « X = \begin{pmatrix} … \end{pmatrix} » (ou bmatrix, vmatrix, matrix, \left(\begin{array}{ccc} … \end{array}\right)).
    /// La lettre ne doit pas suivre une autre lettre, un antislash, un point (« 2.A ») ni une accolade (« A^{-1} ») :
    /// on ne veut que les définitions, pas les résultats intermédiaires.
    /// </summary>
    [GeneratedRegex(@"(?<![A-Za-z\\.!}^_{])([A-Z])\s*=\s*(?:\\left\s*[(\[]\s*)?\\begin\{(pmatrix|bmatrix|Bmatrix|vmatrix|matrix|array)\}(?:\{[^}]*\})?(.*?)\\end\{\2\}",
        RegexOptions.Singleline)]
    private static partial Regex Definition();

    /// <summary>\frac{a}{b}, \dfrac{a}{b}, \tfrac{a}{b} → (a)/(b).</summary>
    [GeneratedRegex(@"\\[dt]?frac\s*\{([^{}]*)\}\s*\{([^{}]*)\}")]
    private static partial Regex Fraction();

    /// <summary>Petits espaces et commandes de mise en forme LaTeX qui ne changent pas la valeur.</summary>
    [GeneratedRegex(@"\\[,;:! ]|\\quad|\\qquad|~|\$")]
    private static partial Regex Espaces();

    /// <summary>
    /// Les matrices définies dans les textes, dans l'ordre d'apparition (la première définition d'un nom l'emporte).
    /// I et T sont laissés de côté : la calculatrice les réserve à l'identité (I3) et à la transposée (A^T).
    /// </summary>
    public static IReadOnlyList<(string Nom, MatriceRationnelle Matrice)> Extraire(IEnumerable<string?> textes)
    {
        var trouvees = new List<(string, MatriceRationnelle)>();
        var noms = new HashSet<string>();
        foreach (string? texte in textes)
        {
            if (string.IsNullOrEmpty(texte) || !texte.Contains(@"\begin", StringComparison.Ordinal)) continue;
            foreach (Match m in Definition().Matches(texte))
            {
                string nom = m.Groups[1].Value;
                if (nom is "I" or "T" || noms.Contains(nom)) continue;
                if (Lire(m.Groups[3].Value) is { } matrice)
                {
                    noms.Add(nom);
                    trouvees.Add((nom, matrice));
                }
            }
        }
        return trouvees;
    }

    /// <summary>Lit le contenu « 1 &amp; 2 \\ 3 &amp; 4 » ; null si une case n'est pas un nombre exact ou si les lignes n'ont pas la même longueur.</summary>
    private static MatriceRationnelle? Lire(string contenu)
    {
        var lignes = contenu.Split(@"\\")
            .Select(l => l.Replace(@"\hline", "").Trim())
            .Where(l => l.Length > 0)
            .Select(l => l.Split('&'))
            .ToList();
        if (lignes.Count is 0 or > TailleMax) return null;
        int colonnes = lignes[0].Length;
        if (colonnes > TailleMax || lignes.Any(l => l.Length != colonnes)) return null;

        var valeurs = new Rationnel[lignes.Count, colonnes];
        for (int i = 0; i < lignes.Count; i++)
        for (int j = 0; j < colonnes; j++)
        {
            if (LireCase(lignes[i][j]) is not { } r) return null;
            valeurs[i, j] = r;
        }
        return new MatriceRationnelle(lignes.Count, colonnes, (i, j) => valeurs[i, j]);
    }

    /// <summary>Une case : « 3 », « -1 », « 2{,}5 », « \frac{1}{2} », « -\dfrac{3}{4} ». Null si ce n'est pas un nombre exact.</summary>
    private static Rationnel? LireCase(string brut)
    {
        string texte = Espaces().Replace(brut, "")
            .Replace("{,}", ",")
            .Replace(@"\times", "*")
            .Replace(@"\cdot", "*");
        texte = Fraction().Replace(texte, "($1)/($2)").Trim();
        if (texte.Length == 0) return null;
        try
        {
            return new Calculateur().Evaluer(texte) is Nombre { Exact: { } r } ? r : null;
        }
        catch (ErreurCalcul)
        {
            return null; // une lettre, un indice… : pas une matrice de nombres
        }
        catch (Exception e) when (e is OverflowException or DivideByZeroException)
        {
            return null;
        }
    }
}
