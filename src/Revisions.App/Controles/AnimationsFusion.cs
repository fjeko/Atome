using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using Revisions.App.Services;

namespace Revisions.App.Controles;

/// <summary>
/// Animation n° 2 du design Fusion : le remplissage des barres (0,6 s).
/// On écrit <c>ds:Remplissage.Valeur="{Binding Avancement}"</c> à la place de <c>Value</c> : la barre glisse
/// jusqu'à sa nouvelle valeur au lieu d'y sauter. Si Windows réduit les animations, elle y saute.
/// </summary>
public static class Remplissage
{
    private static readonly Duration Duree = TimeSpan.FromMilliseconds(600);

    public static readonly DependencyProperty ValeurProperty = DependencyProperty.RegisterAttached(
        "Valeur", typeof(double), typeof(Remplissage), new PropertyMetadata(0.0, QuandLaValeurChange));

    public static double GetValeur(DependencyObject o) => (double)o.GetValue(ValeurProperty);
    public static void SetValeur(DependencyObject o, double v) => o.SetValue(ValeurProperty, v);

    private static void QuandLaValeurChange(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not RangeBase barre) return;
        double cible = (double)e.NewValue;
        if (Mouvement.Reduit)
        {
            barre.BeginAnimation(RangeBase.ValueProperty, null); // retire une animation éventuelle
            barre.Value = cible;
            return;
        }
        barre.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(cible, Duree)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }
}

/// <summary>
/// Animation n° 1 du design Fusion : le décompte des XP (1,2 s). Un texte qui compte de sa valeur actuelle
/// jusqu'à <see cref="Valeur"/>, mis en forme par <see cref="Modele"/> (« +{0} XP »).
/// Si la valeur baisse (note annulée) ou si Windows réduit les animations, le nombre change tout de suite.
/// </summary>
public sealed class NombreAnime : TextBlock
{
    private static readonly Duration Duree = TimeSpan.FromMilliseconds(1200);

    public static readonly DependencyProperty ValeurProperty = DependencyProperty.Register(
        nameof(Valeur), typeof(int), typeof(NombreAnime), new PropertyMetadata(0, QuandLaValeurChange));

    public static readonly DependencyProperty ModeleProperty = DependencyProperty.Register(
        nameof(Modele), typeof(string), typeof(NombreAnime), new PropertyMetadata("{0}", (o, _) => ((NombreAnime)o).Afficher()));

    // Nombre réellement affiché pendant le décompte (c'est lui qui est animé).
    private static readonly DependencyProperty AfficheeProperty = DependencyProperty.Register(
        nameof(Affichee), typeof(double), typeof(NombreAnime), new PropertyMetadata(0.0, (o, _) => ((NombreAnime)o).Afficher()));

    public int Valeur { get => (int)GetValue(ValeurProperty); set => SetValue(ValeurProperty, value); }
    public string Modele { get => (string)GetValue(ModeleProperty); set => SetValue(ModeleProperty, value); }
    private double Affichee { get => (double)GetValue(AfficheeProperty); set => SetValue(AfficheeProperty, value); }

    private static void QuandLaValeurChange(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        var nombre = (NombreAnime)o;
        int cible = (int)e.NewValue;
        if (Mouvement.Reduit || cible <= (int)e.OldValue)
        {
            nombre.BeginAnimation(AfficheeProperty, null);
            nombre.Affichee = cible;
            return;
        }
        nombre.BeginAnimation(AfficheeProperty, new DoubleAnimation(cible, Duree)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private void Afficher() => Text = string.Format(CultureInfo.CurrentCulture, Modele, (int)Math.Round(Affichee));
}
