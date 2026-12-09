namespace Revisions.Core.Options;

/// <summary>
/// Option du BTS SIO choisie par l'étudiant (SLAM ou SISR) et règle qui en découle :
/// le Bloc 2 de l'autre option est masqué, tout le reste est toujours montré.
/// </summary>
public static class OptionBts
{
    public const string Slam = "SLAM";
    public const string Sisr = "SISR";
    public const string LesDeux = "Les deux";

    /// <summary>Préfixe d'id des packs libres du Bloc 2 SLAM.</summary>
    public const string PrefixeLibreSlam = "libre-b2-";
    /// <summary>Préfixe d'id des packs libres du Bloc 2 SISR.</summary>
    public const string PrefixeLibreSisr = "libre-sisr-";

    /// <summary>Valeur enregistrée valide (« SLAM », « SISR », « Les deux »), ou null si absente ou inconnue (= pas choisi).</summary>
    public static string? Normaliser(string? valeur) => valeur switch
    {
        Slam => Slam,
        Sisr => Sisr,
        LesDeux => LesDeux,
        _ => null,
    };

    /// <summary>Pack du Bloc 2 SLAM : matière contenant « SLAM », ou id de cours libre « libre-b2-… ».</summary>
    public static bool EstBloc2Slam(string packId, string matiere) =>
        matiere.Contains(Slam, StringComparison.OrdinalIgnoreCase)
        || packId.StartsWith(PrefixeLibreSlam, StringComparison.Ordinal);

    /// <summary>Pack du Bloc 2 SISR : matière contenant « SISR », ou id de cours libre « libre-sisr-… ».</summary>
    public static bool EstBloc2Sisr(string packId, string matiere) =>
        matiere.Contains(Sisr, StringComparison.OrdinalIgnoreCase)
        || packId.StartsWith(PrefixeLibreSisr, StringComparison.Ordinal);

    /// <summary>
    /// Ce pack doit-il être masqué pour cette option ? Seul le Bloc 2 de l'autre option l'est ;
    /// « Les deux » et « pas choisi » (null) ne masquent rien. Un pack qui se réclame des deux options n'est jamais masqué.
    /// </summary>
    public static bool EstMasque(string? option, string packId, string matiere)
    {
        bool slam = EstBloc2Slam(packId, matiere), sisr = EstBloc2Sisr(packId, matiere);
        return Normaliser(option) switch
        {
            Slam => sisr && !slam,
            Sisr => slam && !sisr,
            _ => false,
        };
    }
}
