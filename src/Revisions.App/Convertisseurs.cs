using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Revisions.App;

/// <summary>Visible seulement si le texte reçu est égal au paramètre : affiche la section choisie des Réglages.</summary>
public sealed class VisibleSiEgalConvertisseur : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        // ToString : la comparaison marche aussi avec une énumération (ex. l'état de la voix naturelle).
        Equals(value?.ToString(), parameter as string) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Affiche un élément seulement si la valeur est « vraie » : booléen vrai, texte non vide, objet non nul.</summary>
/// <remarks>Avec le paramètre « inverse », la logique est retournée.</remarks>
public sealed class VisibleSiConvertisseur : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool vrai = value switch
        {
            bool b => b,
            string s => s.Length > 0,
            null => false,
            _ => true,
        };
        if (parameter as string == "inverse") vrai = !vrai;
        return vrai ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Transforme une fraction (0 à 1) en largeur « étoile » de grille : sert aux barres de progression dessinées à la main.</summary>
public sealed class FractionEnEtoilesConvertisseur : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double f = value is double d ? Math.Clamp(d, 0, 1) : 0;
        if (parameter as string == "reste") f = 1 - f;
        // Une étoile à 0 est valide ; la partie restante garde « * » : le total reste à 1.
        return new GridLength(f, GridUnitType.Star);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
