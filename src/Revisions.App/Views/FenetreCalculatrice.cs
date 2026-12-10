using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Revisions.App.ViewModels;

namespace Revisions.App.Views;

/// <summary>
/// Fenêtre flottante qui contient la calculatrice. C'est une vraie fenêtre (et pas un panneau dans la fenêtre
/// principale) : ainsi elle passe au-dessus de la carte de révision, qui est un composant WebView2 toujours dessiné
/// par-dessus le reste, et on peut la poser où l'on veut, même hors d'Atome.
/// Elle reste toujours entière à l'écran : sa position est ramenée dans la zone utile de l'écran (sans la barre
/// des tâches) à chaque ouverture et quand elle grandit (aide ouverte, grande matrice).
/// </summary>
public sealed class FenetreCalculatrice : Window
{
    public VueCalculatrice Vue { get; } = new();
    private readonly MainViewModel _principal;
    private bool _dejaPlacee;

    public FenetreCalculatrice(Window proprietaire, MainViewModel principal)
    {
        _principal = principal;
        var modele = principal.Calculatrice;
        Owner = proprietaire;                // reste au-dessus d'Atome, disparaît avec lui
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;           // coins arrondis et ombre de la carte
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Title = "Calculatrice";
        Vue.DataContext = modele;
        Vue.Margin = new Thickness(16);      // place pour l'ombre
        Content = Vue;
        Services.ServiceTheme.Habiller(this);
        Background = Brushes.Transparent;
        // Ctrl + K referme aussi la calculatrice quand c'est elle qui a le focus.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                modele.Fermer();
                e.Handled = true;
            }
        };
        // Elle grandit (aide, matrice 4×4…) : on la remonte si le bas sort de l'écran.
        SizeChanged += (_, _) => { if (IsVisible && _dejaPlacee) GarderDansEcran(); };
        Closing += (_, _) => MemoriserPosition();
    }

    /// <summary>
    /// Affiche ou cache la fenêtre. Première ouverture : à la dernière position connue (même d'un lancement précédent),
    /// sinon en bas à droite d'Atome ; toujours ramenée dans l'écran.
    /// </summary>
    public void Afficher(bool afficher)
    {
        if (!afficher)
        {
            MemoriserPosition();
            Hide();
            Owner?.Activate(); // le focus retourne à l'exercice
            return;
        }
        Show();
        // La taille réelle n'est connue qu'après le premier affichage : on place la fenêtre à ce moment-là.
        Dispatcher.BeginInvoke(Placer, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void Placer()
    {
        if (!_dejaPlacee)
        {
            _dejaPlacee = true;
            if (!LirePositionMemorisee() && Owner is { } p && PresentationSource.FromVisual(p) is { } source)
            {
                // Coin bas-droit d'Atome, converti des pixels écran en unités WPF.
                var coin = source.CompositionTarget.TransformFromDevice.Transform(p.PointToScreen(new Point(p.ActualWidth, p.ActualHeight)));
                Left = coin.X - ActualWidth - 8;
                Top = coin.Y - ActualHeight - 8;
            }
        }
        GarderDansEcran();
    }

    /// <summary>Ramène la fenêtre entière dans la zone utile de l'écran où se trouve Atome (barre des tâches exclue).</summary>
    private void GarderDansEcran()
    {
        Rect zone = ZoneUtile();
        double largeur = ActualWidth, hauteur = ActualHeight;
        // Plus haute que l'écran (très petit écran) : on garde au moins le haut visible, là où sont les boutons.
        Left = Math.Max(zone.Left, Math.Min(Left, zone.Right - largeur));
        Top = Math.Max(zone.Top, Math.Min(Top, zone.Bottom - hauteur));
    }

    /// <summary>Zone utile (sans barre des tâches) de l'écran qui contient Atome, en unités WPF ; l'écran principal à défaut.</summary>
    private Rect ZoneUtile()
    {
        if (Owner is { } p && PresentationSource.FromVisual(p) is { } source)
        {
            var handle = new WindowInteropHelper(p).Handle;
            var ecran = MonitorFromWindow(handle, MonitorDefaultToNearest);
            var infos = new InfosEcran { Taille = Marshal.SizeOf<InfosEcran>() };
            if (ecran != IntPtr.Zero && GetMonitorInfo(ecran, ref infos))
            {
                var versWpf = source.CompositionTarget.TransformFromDevice;
                var hautGauche = versWpf.Transform(new Point(infos.Travail.Gauche, infos.Travail.Haut));
                var basDroit = versWpf.Transform(new Point(infos.Travail.Droite, infos.Travail.Bas));
                return new Rect(hautGauche, basDroit);
            }
        }
        return SystemParameters.WorkArea;
    }

    // ---- Mémoire de la position (d'un lancement à l'autre) ---------------------------------------

    private void MemoriserPosition()
    {
        if (!_dejaPlacee || double.IsNaN(Left) || double.IsNaN(Top)) return;
        try
        {
            _principal.PositionCalculatrice = string.Create(CultureInfo.InvariantCulture, $"{Left:0};{Top:0}");
        }
        catch (Exception)
        {
            // Mémoriser la position est un confort : on ne gêne jamais l'utilisation pour ça.
        }
    }

    private bool LirePositionMemorisee()
    {
        string? texte;
        try { texte = _principal.PositionCalculatrice; }
        catch (Exception) { return false; }
        var parties = texte?.Split(';');
        if (parties is not { Length: 2 }
            || !double.TryParse(parties[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
            || !double.TryParse(parties[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
            return false;
        Left = x;
        Top = y;
        return true;
    }

    // ---- Windows : zone utile de l'écran qui contient une fenêtre --------------------------------

    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle { public int Gauche, Haut, Droite, Bas; }

    [StructLayout(LayoutKind.Sequential)]
    private struct InfosEcran
    {
        public int Taille;
        public Rectangle Ecran;
        public Rectangle Travail;
        public uint Options;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr fenetre, uint options);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr ecran, ref InfosEcran infos);
}
