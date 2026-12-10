using System.Windows;
using System.Windows.Media;

namespace Revisions.App.Services;

/// <summary>
/// Thème « Fusion » (docs/design-atome.md) : choisit le dictionnaire de couleurs sombre ou clair
/// (<c>Themes/Fusion.Sombre.xaml</c>, <c>Themes/Fusion.Clair.xaml</c>) et l'échange à chaud dans les ressources
/// de l'application. Les styles de <c>Themes/Fusion.xaml</c> utilisent des DynamicResource : tout change tout de suite.
/// </summary>
/// <remarks>
/// Le mode (sombre ou clair) vient du thème choisi dans les Réglages : « Comme Windows » (réglage par défaut)
/// suit le mode d'application de Windows. Les couleurs et polices de Fusion passent par la palette (Themes.Resoudre) et les jetons
/// (Themes/Jetons.xaml) : tous les écrans les suivent ; seul l'écran de révision a une mise en page spécifique (Themes/Fusion.xaml).
/// </remarks>
public static class ServiceFusion
{
    private static ResourceDictionary? _courant;

    /// <summary>Vrai si le dictionnaire sombre est en place.</summary>
    public static bool Sombre { get; private set; }

    /// <summary>Met en place les couleurs Fusion sombres ou claires.</summary>
    public static void Appliquer(bool sombre)
    {
        // Effet du bouton principal de tous les écrans : lueur de la couleur d'accent en sombre, ombre douce en clair.
        // (On le fabrique ici car l'accent peut être celui choisi dans les Réglages.)
        var accent = ServiceTheme.PaletteCourante?.Accent;
        var teinte = accent is { } a ? ServiceTheme.VersWpf(a) : Color.FromRgb(0x22, 0xD3, 0xEE);
        var effet = sombre
            ? new System.Windows.Media.Effects.DropShadowEffect { Color = teinte, BlurRadius = 22, ShadowDepth = 0, Opacity = 0.45 }
            : new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x1B, 0x22, 0x50), BlurRadius = 12, ShadowDepth = 3, Direction = 270, Opacity = 0.2 };
        effet.Freeze();
        Application.Current.Resources["Effet.BoutonPrincipal"] = effet;

        // Outil de développement : REVISIONS_FUSION=clair ou sombre impose le mode (pour comparer les deux rendus).
        if (Environment.GetEnvironmentVariable("REVISIONS_FUSION") is { } force) sombre = !force.Equals("clair", StringComparison.OrdinalIgnoreCase);
        var fusions = Application.Current.Resources.MergedDictionaries;
        var neuf = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Themes/Fusion.{(sombre ? "Sombre" : "Clair")}.xaml", UriKind.Absolute),
        };
        if (_courant is not null) fusions.Remove(_courant);
        fusions.Add(neuf); // en dernier : ses noms « Fusion.* » ne sont écrits nulle part ailleurs
        _courant = neuf;
        Sombre = sombre;

        // Éléments propres au design Fusion :
        // le titre d'écran en dégradé et le halo lumineux derrière les écrans.
        bool neutre = ServiceTheme.PaletteCourante is { Fond: { } fond, Accent: { } accentPalette }
                      && (accentPalette.Hex is "#22D3EE" or "#4F46E5") // pas d'accent personnalisé
                      && (fond.Hex.Equals("#0A0D18", StringComparison.OrdinalIgnoreCase)
                                                                              || fond.Hex.Equals("#F3F5FA", StringComparison.OrdinalIgnoreCase));
        var ressources = Application.Current.Resources;
        SuivreTheme(neutre, sombre);
        // Thème neutre : SuivreTheme a retiré le halo propre aux thèmes colorés. On le refabrique ici (et pas dans Fusion.xaml, dont le
        // pinceau garde les couleurs de l'ancien mode quand on change de thème à chaud : halo sombre sous un thème clair).
        if (neutre && Application.Current.TryFindResource("Fusion.Couleur.Halo") is Color haloCouleur)
        {
            var halo = new RadialGradientBrush { Center = new Point(0.5, 0), GradientOrigin = new Point(0.5, 0), RadiusX = 0.55, RadiusY = 0.9 };
            halo.GradientStops.Add(new GradientStop(haloCouleur, 0));
            halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, haloCouleur.R, haloCouleur.G, haloCouleur.B), 1));
            halo.Freeze();
            Application.Current.Resources["Fusion.Halo"] = halo;
        }
        // Titres d'écran en dégradé et halo : toujours, dans les couleurs du thème (le dégradé suit l'accent).
        ressources["Pinceau.TitreEcran"] = Application.Current.TryFindResource("Fusion.Degrade") ?? Application.Current.TryFindResource("Pinceau.Texte");
        ressources["Halo.Opacite"] = 1.0;
    }

    /// <summary>Noms des ressources « Fusion.* » que l'on a redéfinies pour un thème coloré (à retirer au changement de thème).</summary>
    private static readonly List<string> _surcharges = [];

    /// <summary>
    /// Avec un thème coloré (Océan, Braise, Framboise…) ou une couleur d'accent choisie, les éléments Fusion (carte héros, mascotte,
    /// anneaux, lueurs, halo) prennent les couleurs de la palette au lieu du cyan et de l'indigo d'origine.
    /// On écrit pour cela des ressources de même nom directement dans l'application : elles passent avant celles du dictionnaire.
    /// </summary>
    private static void SuivreTheme(bool neutre, bool sombre)
    {
        var ressources = Application.Current.Resources;
        foreach (string cle in _surcharges) ressources.Remove(cle);
        _surcharges.Clear();
        if (neutre || ServiceTheme.CharteCourante is not { } c) return;

        void Poser(string cle, object valeur)
        {
            ressources[cle] = valeur;
            _surcharges.Add(cle);
        }
        // Une couleur et le pinceau du même nom (Fusion.Couleur.X et Fusion.X).
        void Teinte(string nom, Revisions.Core.Apparence.Couleur couleur, byte alpha = 255)
        {
            var wpf = ServiceTheme.VersWpf(couleur, alpha);
            Poser($"Fusion.Couleur.{nom}", wpf);
            var pinceau = new SolidColorBrush(wpf);
            pinceau.Freeze();
            Poser($"Fusion.{nom}", pinceau);
        }
        SolidColorBrush Voile(Revisions.Core.Apparence.Couleur couleur, double opacite)
        {
            var p = new SolidColorBrush(ServiceTheme.VersWpf(couleur)) { Opacity = opacite };
            p.Freeze();
            return p;
        }

        var accent = c.Accent;
        var clair = Revisions.Core.Apparence.Couleur.Blanc;
        var noir = Revisions.Core.Apparence.Couleur.Noir;
        var accent2 = sombre ? accent.Melanger(clair, 0.35) : accent.Melanger(noir, 0.3);

        // Neutres de la palette.
        Teinte("Fond", c.Fond);
        Teinte("Surface", c.Surface);
        Teinte("Bordure", c.Bordure);
        Teinte("Texte", c.Texte);
        Teinte("Attenue", c.TexteSecondaire);
        Teinte("Libelle", c.TexteDiscret);
        Teinte("Creux", c.Fond.Melanger(c.Surface, 0.5));
        Teinte("Piste", c.Surface.Melanger(c.Texte, sombre ? 0.14 : 0.10));
        Teinte("Puce", c.Surface.Melanger(c.Texte, sombre ? 0.04 : 0.03));

        // Accent : pinceaux pleins, voiles, texte, dégradé.
        Teinte("Accent", accent);
        Teinte("Accent2", accent2);
        Poser("Fusion.SurAccent", Frozen(new SolidColorBrush(ServiceTheme.VersWpf(c.SurAccent))));
        Poser("Fusion.AccentTexte", Frozen(new SolidColorBrush(ServiceTheme.VersWpf(c.AccentTexte))));
        Poser("Fusion.AccentFond", Voile(accent, 0.12));
        Poser("Fusion.AccentBord", Voile(accent, 0.50));
        var degrade = new LinearGradientBrush(ServiceTheme.VersWpf(accent2), ServiceTheme.VersWpf(accent), new Point(0, 0), new Point(1, 0));
        degrade.Freeze();
        Poser("Fusion.Degrade", degrade);

        // Halo du fond et de la carte héros : une teinte de l'accent très peu marquée.
        var halo = c.Surface.Melanger(accent, sombre ? 0.22 : 0.16);
        Poser("Fusion.Couleur.Halo", ServiceTheme.VersWpf(halo));
        Poser("Fusion.Couleur.HaloVide", ServiceTheme.VersWpf(halo, 0));
        var fondHalo = new RadialGradientBrush { Center = new Point(0.5, 0), GradientOrigin = new Point(0.5, 0), RadiusX = 0.55, RadiusY = 0.9 };
        fondHalo.GradientStops.Add(new GradientStop(ServiceTheme.VersWpf(halo), 0));
        fondHalo.GradientStops.Add(new GradientStop(ServiceTheme.VersWpf(halo, 0), 1));
        fondHalo.Freeze();
        Poser("Fusion.Halo", fondHalo);

        // Mascotte : orbites, électrons, noyau.
        Teinte("OrbiteA", accent, 0xA6);
        Teinte("OrbiteB", accent2, 0x80);
        Teinte("ElectronA", sombre ? accent2 : accent.Melanger(clair, 0.15));
        Teinte("ElectronB", accent.Melanger(clair, 0.3));
        var noyau = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.28), Center = new Point(0.45, 0.4), RadiusX = 0.75, RadiusY = 0.75 };
        noyau.GradientStops.Add(new GradientStop(ServiceTheme.VersWpf(accent.Melanger(clair, sombre ? 0.8 : 0.9)), 0));
        // Thème clair : un noyau lumineux et joyeux (accent éclairci, bord à peine assombri) au lieu d'une bille sombre.
        noyau.GradientStops.Add(new GradientStop(ServiceTheme.VersWpf(sombre ? accent : accent.Melanger(clair, 0.25)), 0.45));
        noyau.GradientStops.Add(new GradientStop(ServiceTheme.VersWpf(accent.Melanger(noir, sombre ? 0.45 : 0.1)), 1));
        noyau.Freeze();
        Poser("Fusion.Noyau", noyau);

        // Lueurs : de la couleur d'accent en thème sombre, ombre douce en clair.
        Effet(sombre ? ServiceTheme.VersWpf(accent) : Color.FromRgb(0x1B, 0x22, 0x50), sombre ? 28 : 14, sombre ? 0 : 3, sombre ? 0.5 : 0.22, "Bouton");
        Effet(sombre ? ServiceTheme.VersWpf(accent) : Color.FromRgb(0x1B, 0x22, 0x50), sombre ? 14 : 6, sombre ? 0 : 3, sombre ? 0.6 : 0.18, "Barre");
        Effet(sombre ? ServiceTheme.VersWpf(accent) : Color.FromRgb(0x1B, 0x22, 0x50), sombre ? 14 : 10, sombre ? 0 : 3, sombre ? 0.6 : 0.22, "Mascotte");

        void Effet(Color couleur, double flou, double profondeur, double opacite, string nom)
        {
            var e = new System.Windows.Media.Effects.DropShadowEffect { Color = couleur, BlurRadius = flou, ShadowDepth = profondeur, Direction = 270, Opacity = opacite };
            e.Freeze();
            Poser($"Fusion.Lueur.{nom}", e);
        }
        static T Frozen<T>(T objet) where T : Freezable { objet.Freeze(); return objet; }
    }

    /// <summary>Couleur d'un jeton Fusion (par exemple « Accent »), pour le contenu web qui a besoin de valeurs CSS.</summary>
    public static Color Couleur(string nom) =>
        Application.Current.TryFindResource($"Fusion.Couleur.{nom}") is Color c ? c : Colors.Magenta;

    /// <summary>Couleur d'un jeton, au format CSS « #RRGGBB » (l'opacité éventuelle est ajoutée en « #RRGGBBAA »).</summary>
    public static string Css(string nom)
    {
        var c = Couleur(nom);
        return c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}";
    }
}
