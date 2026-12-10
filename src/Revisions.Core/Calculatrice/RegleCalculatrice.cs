using Revisions.Core.TdGroupe;

namespace Revisions.Core.Calculatrice;

/// <summary>
/// Où la calculatrice est disponible : les exercices de mathématiques, sauf ceux dont le but est justement
/// de faire le calcul à la main (somme, produit, puissance de matrices, vérification d'un inverse, M² d'un graphe…).
/// </summary>
public static class RegleCalculatrice
{
    /// <summary>Message affiché quand la calculatrice est grisée.</summary>
    public const string RaisonCalculAMain =
        "Cet exercice t'entraîne justement à faire le calcul à la main : la calculatrice est désactivée ici. " +
        "Elle t'attend sur les exercices suivants, notamment les situations concrètes.";

    /// <summary>Sujets (préfixe du générateur, clé du sujet) dont l'exercice est un calcul à faire à la main.</summary>
    private static readonly HashSet<(string Prefixe, string Cle)> CalculsAMain =
    [
        ("MAT", "SommeDifference"), ("MAT", "Reel"), ("MAT", "Transposee"), ("MAT", "Produit"),
        ("MAT", "NonCommutativite"), ("MAT", "Puissance"),
        ("INV", "verifier"),            // vérifier une matrice inverse = faire le produit AB soi-même
        ("GRA", "chemins"), ("GRA", "fermeture"), // M² et puissances booléennes, à la main
    ];

    /// <summary>Vrai si la matière est les mathématiques (« Mathématiques », « Maths », sans tenir compte des accents ni de la casse).</summary>
    public static bool EstMatiereMaths(string? matiere)
    {
        if (string.IsNullOrWhiteSpace(matiere)) return false;
        string m = new string(matiere.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray())
            .ToLowerInvariant();
        return m.StartsWith("math");
    }

    /// <summary>Message affiché quand la calculatrice est grisée parce que toutes les matrices sont petites.</summary>
    public const string RaisonPetitesMatrices =
        "Avec des matrices 2×2 au plus, le calcul se fait à la main : la calculatrice est désactivée ici. " +
        "Elle revient dès que les matrices sont plus grandes (2×3, 3×2, 3×3…).";

    /// <summary>Taille au-delà de laquelle la calculatrice est permise : jusqu'à 2×2, on calcule à la main.</summary>
    public const int TaillePetite = 2;

    /// <summary>Vrai s'il y a au moins une matrice et qu'aucune ne dépasse 2×2 (lignes et colonnes ≤ 2).</summary>
    public static bool QueDesPetitesMatrices(IEnumerable<(int Lignes, int Colonnes)> tailles)
    {
        var liste = tailles.ToList();
        return liste.Count > 0 && liste.All(t => t.Lignes <= TaillePetite && t.Colonnes <= TaillePetite);
    }

    /// <summary>Tailles de toutes les matrices d'un exercice : écrites dans l'énoncé, fournies (tableau) et attendues en réponse.</summary>
    public static IEnumerable<(int Lignes, int Colonnes)> TaillesMatrices(ExerciceTd e) =>
        ExtractionMatrices.Extraire([e.Enonce, .. e.Questions.Select(q => q.Intitule)]).Select(m => (m.Matrice.Lignes, m.Matrice.Colonnes))
            .Concat((e.Matrices ?? []).Select(m => (m.Valeur.Lignes, m.Valeur.Colonnes)))
            .Concat(e.Questions.Select(q => q.Attendu).OfType<ReponseMatrice>().Select(r => (r.Valeur.Lignes, r.Valeur.Colonnes)));

    /// <summary>
    /// Raison de désactiver la calculatrice pour ce sujet, ou null si elle est permise. Un sujet « calcul à la main »
    /// n'est grisé que si ses matrices font toutes au plus 2×2 (ou si on ne connaît pas leur taille) :
    /// à partir de 2×3 ou 3×2, la calculatrice est permise.
    /// </summary>
    public static string? Raison(string prefixe, string cle, IEnumerable<(int Lignes, int Colonnes)>? tailles = null)
    {
        if (!CalculsAMain.Contains((prefixe, cle))) return null;
        var liste = tailles?.ToList() ?? [];
        return liste.Count == 0 || QueDesPetitesMatrices(liste) ? RaisonCalculAMain : null;
    }

    /// <summary>Renseigne la matière et la règle de la calculatrice sur un exercice qui ne les a pas encore.</summary>
    public static ExerciceTd Marquer(ExerciceTd e, string matiere, string prefixe, string cle) =>
        e with { Matiere = e.Matiere ?? matiere, SansCalculatrice = e.SansCalculatrice ?? Raison(prefixe, cle, TaillesMatrices(e)) };
}
