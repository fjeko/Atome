namespace Revisions.Core.Apparence;

/// <summary>Un thème proposé dans les réglages.</summary>
/// <param name="Cle">Nom technique enregistré dans les réglages.</param>
/// <param name="Nom">Nom affiché.</param>
/// <param name="Sombre">Vrai : sombre ; faux : clair ; null : suit le réglage de Windows.</param>
/// <param name="Accent">Couleur d'accent du thème, ou null pour celle de Windows.</param>
/// <param name="Fond">Couleur de fond des fenêtres, ou null pour le fond habituel de Windows.</param>
/// <param name="Feuille">Couleur de fond des zones de lecture (cours, cartes), ou null pour le blanc / gris foncé habituel.</param>
public sealed record ThemeApp(string Cle, string Nom, bool? Sombre, Couleur? Accent = null, Couleur? Fond = null, Couleur? Feuille = null);

/// <summary>Toutes les couleurs finales à appliquer, une fois le thème et l'accent choisis.</summary>
/// <param name="Sombre">Base sombre ou claire.</param>
/// <param name="AccentImpose">Vrai si l'accent vient du thème ou de l'utilisateur (sinon : accent de Windows).</param>
/// <param name="Accent">Couleur d'accent (boutons principaux, sélection, barres).</param>
/// <param name="TexteSurAccent">Noir ou blanc, lisible sur l'accent.</param>
/// <param name="AccentTexte">Variante de l'accent lisible comme texte ou lien sur la feuille.</param>
/// <param name="Fond">Fond des fenêtres, ou null pour celui de Windows.</param>
/// <param name="Feuille">Fond des zones de lecture.</param>
/// <param name="Texte">Texte principal.</param>
/// <param name="Discret">Texte secondaire.</param>
/// <param name="Bord">Traits et bordures.</param>
/// <param name="FondDoux">Fond des encadrés, du code et des en-têtes de tableau.</param>
public sealed record Palette(
    bool Sombre,
    bool AccentImpose,
    Couleur Accent,
    Couleur TexteSurAccent,
    Couleur AccentTexte,
    Couleur? Fond,
    Couleur Feuille,
    Couleur Texte,
    Couleur Discret,
    Couleur Bord,
    Couleur FondDoux);

/// <summary>Liste des thèmes et calcul de la palette finale.</summary>
public static class Themes
{
    /// <summary>Thème du premier lancement : « Comme Windows » (design Fusion : sombre si Windows est sombre, clair sinon). Un thème déjà choisi est toujours gardé.</summary>
    public const string CleParDefaut = "systeme";

    /// <summary>
    /// « Comme Windows », Clair, Sombre, puis trois thèmes colorés (Crépuscule, Braise : sombres ; Menthe : clair) :
    /// l'écran Réglages les range en blocs « Sombres » et « Clairs » de même taille, d'après <see cref="ThemeApp.Sombre"/>.
    /// </summary>
    public static readonly IReadOnlyList<ThemeApp> Tous =
    [
        new("systeme", "Comme Windows", null),
        new("clair", "Clair", false),
        new("sombre", "Sombre", true),
        new("crepuscule", "Crépuscule", true, Couleur.Parse("#B69CFF"), Couleur.Parse("#19142B"), Couleur.Parse("#211B38")),
        new("braise", "Braise", true, Couleur.Parse("#FF7A59"), Couleur.Parse("#1F1311"), Couleur.Parse("#2B1B17")),
        new("menthe", "Menthe", false, Couleur.Parse("#0F7B5F"), Couleur.Parse("#E8F3EE"), Couleur.Parse("#F6FBF8")),
        new("rose", "Rose", false, Couleur.Parse("#C2256D"), Couleur.Parse("#FCEEF5"), Couleur.Parse("#FFF8FB")),
        // Thèmes « Sauge » : même direction artistique que le portfolio de Florian (crème et vert sauge / noir verdâtre), avec un quadrillage de fond.
        new("sauge", "Sauge", false, Couleur.Parse("#2C6A4C"), Couleur.Parse("#F6F3EB"), Couleur.Parse("#FFFDF7")),
        new("sauge-nuit", "Sauge nuit", true, Couleur.Parse("#8FCAA5"), Couleur.Parse("#111612"), Couleur.Parse("#1A211B")),
    ];

    /// <summary>Couleurs d'accent proposées en un clic (un champ libre « #RRGGBB » existe aussi).</summary>
    public static readonly IReadOnlyList<(string Nom, Couleur Couleur)> Accents =
    [
        ("Bleu", Couleur.Parse("#2F7DE1")),
        ("Turquoise", Couleur.Parse("#0E9AA7")),
        ("Vert", Couleur.Parse("#2E9E5B")),
        ("Jaune", Couleur.Parse("#D9A300")),
        ("Orange", Couleur.Parse("#E8731C")),
        ("Rouge", Couleur.Parse("#D64545")),
        ("Rose", Couleur.Parse("#D8498F")),
        ("Violet", Couleur.Parse("#8B5CF6")),
        ("Indigo", Couleur.Parse("#5B6CE0")),
        ("Gris", Couleur.Parse("#6B7785")),
    ];

    // Couleurs de base des thèmes neutres (les mêmes que dans Web/app.css).
    private static readonly Couleur FeuilleClaire = Couleur.Blanc, FeuilleSombre = Couleur.Parse("#26262B");
    // Couleurs du design Fusion (docs/design-atome.md), pour les thèmes neutres.
    private static readonly Couleur FusionFondSombre = Couleur.Parse("#0A0D18"), FusionFeuilleSombre = Couleur.Parse("#111630"),
        FusionTexteSombre = Couleur.Parse("#E8EBF7"), FusionAccentSombre = Couleur.Parse("#22D3EE");
    private static readonly Couleur FusionFondClair = Couleur.Parse("#F3F5FA"), FusionTexteClair = Couleur.Parse("#0F1430"),
        FusionAccentClair = Couleur.Parse("#4F46E5");
    private static readonly Couleur TexteClair = Couleur.Parse("#1B1B1B"), TexteSombre = Couleur.Parse("#F2F2F2");

    /// <summary>Thème correspondant à une clé ; une clé inconnue donne le thème par défaut.</summary>
    public static ThemeApp Trouver(string? cle) =>
        Tous.FirstOrDefault(t => t.Cle == cle) ?? Tous[0];

    /// <summary>Calcule la palette finale.</summary>
    /// <param name="theme">Thème choisi.</param>
    /// <param name="accentPerso">Couleur d'accent choisie par l'utilisateur (prioritaire), ou null.</param>
    /// <param name="systemeSombre">Windows est-il en mode sombre ? (pour le thème « Comme Windows »)</param>
    /// <param name="accentSysteme">Couleur d'accent de Windows.</param>
    public static Palette Resoudre(ThemeApp theme, Couleur? accentPerso, bool systemeSombre, Couleur accentSysteme)
    {
        bool sombre = theme.Sombre ?? systemeSombre;
        // Les trois thèmes sans couleurs propres (Comme Windows, Clair, Sombre) prennent le design Fusion :
        // cyan sur fond nuit, ou indigo sur fond clair. Les thèmes colorés gardent leurs couleurs.
        bool fusion = theme.Accent is null && theme.Fond is null && theme.Feuille is null;
        Couleur feuille = theme.Feuille ?? (fusion ? (sombre ? FusionFeuilleSombre : Couleur.Blanc) : (sombre ? FeuilleSombre : FeuilleClaire));
        Couleur texte = fusion ? (sombre ? FusionTexteSombre : FusionTexteClair) : (sombre ? TexteSombre : TexteClair);
        Couleur? fondTheme = theme.Fond ?? (fusion ? (sombre ? FusionFondSombre : FusionFondClair) : null);
        Couleur accent = accentPerso ?? theme.Accent ?? (fusion ? (sombre ? FusionAccentSombre : FusionAccentClair) : accentSysteme);

        return new Palette(
            Sombre: sombre,
            AccentImpose: accentPerso is not null || theme.Accent is not null || fusion,
            Accent: accent,
            TexteSurAccent: accent.TexteLisible,
            // Sur la feuille, l'accent sert de texte (liens) : on garantit le contraste « texte normal ».
            AccentTexte: accent.AjusterPourContraste(feuille, 4.5),
            Fond: fondTheme,
            Feuille: feuille,
            Texte: texte,
            // Les nuances sont des mélanges entre le texte et la feuille : elles restent
            // cohérentes quel que soit le thème.
            Discret: texte.Melanger(feuille, 0.35),
            Bord: feuille.Melanger(texte, 0.16),
            FondDoux: feuille.Melanger(texte, 0.06));
    }
}
