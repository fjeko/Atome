using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Revisions.App.Services;
using Revisions.Core.Mascotte;

namespace Revisions.App.Views;

/// <summary>
/// La mascotte (design « Fusion ») : un noyau lumineux avec deux orbites. Son <see cref="Humeur"/> choisit
/// les yeux, la bouche et le petit détail ; elle « respire » (animation de 4 s en boucle) sauf si Windows
/// réduit les animations ou si elle dort.
/// </summary>
/// <remarks>
/// Les six humeurs de la maquette correspondent aux noms historiques de l'application :
/// neutre = <see cref="Humeur.Neutre"/>, content = <see cref="Humeur.Contente"/>, réfléchit = <see cref="Humeur.Curieuse"/>,
/// encourage = <see cref="Humeur.Encourageante"/>, fête = <see cref="Humeur.Fiere"/>, repos = <see cref="Humeur.Endormie"/>.
/// </remarks>
public partial class Mascotte : UserControl
{
    public static readonly DependencyProperty HumeurProperty = DependencyProperty.Register(
        nameof(Humeur), typeof(Humeur), typeof(Mascotte),
        new PropertyMetadata(Humeur.Contente, (o, _) => ((Mascotte)o).Appliquer()));

    public Humeur Humeur
    {
        get => (Humeur)GetValue(HumeurProperty);
        set => SetValue(HumeurProperty, value);
    }

    public Mascotte()
    {
        InitializeComponent();
        Appliquer();
        Loaded += (_, _) => Animer();
        Unloaded += (_, _) => Arreter();
    }

    /// <summary>
    /// Animation n° 3 du design : respiration du noyau (1 → 1,04 → 1 en 4 s, en boucle).
    /// Les orbites et les électrons sont fixes.
    /// </summary>
    private void Animer()
    {
        Arreter();
        if (Mouvement.Reduit || Humeur == Humeur.Endormie) return;

        var respire = new DoubleAnimation(1, 1.04, TimeSpan.FromSeconds(2))
        {
            AutoReverse = true, // 2 s pour gonfler + 2 s pour dégonfler = 4 s
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Respiration.BeginAnimation(ScaleTransform.ScaleXProperty, respire);
        Respiration.BeginAnimation(ScaleTransform.ScaleYProperty, respire);
        // Orbites et électrons restent immobiles : seul le noyau bouge (Arreter les pose à leur place).
    }

    /// <summary>Coupe les animations (la mascotte quitte l'écran, ou elle s'endort).</summary>
    private void Arreter()
    {
        Respiration.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        Respiration.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        PoserElectron(DepA, 0);
        PoserElectron(DepB, 0.41); // sur l'orbite, entre le noyau et le bout
    }

    // Les deux ellipses des orbites (même dessin dans le XAML : centre 68,68, demi-axes 66 et 24).
    private static readonly PathGeometry Trajet = PathGeometry.CreateFromGeometry(new EllipseGeometry(new Point(68, 68), 66, 24));


    /// <summary>Immobile un électron à un endroit de l'orbite (0 = bout droit, 0,5 = bout gauche, 0,25 = en bas) : sans animation, ou pendant le sommeil.</summary>
    private static void PoserElectron(TranslateTransform electron, double part)
    {
        electron.BeginAnimation(TranslateTransform.XProperty, null);
        electron.BeginAnimation(TranslateTransform.YProperty, null);
        Trajet.GetPointAtFractionLength(part, out Point point, out _);
        electron.X = point.X;
        electron.Y = point.Y;
    }

    /// <summary>Montre les yeux, la bouche et le détail de l'humeur choisie.</summary>
    private void Appliquer()
    {
        if (OeilG is null) return; // pendant InitializeComponent
        var h = Humeur;
        static Visibility Si(bool vrai) => vrai ? Visibility.Visible : Visibility.Collapsed;

        // Yeux.
        bool capsules = h is Humeur.Neutre or Humeur.Encourageante or Humeur.Curieuse;
        OeilG.Visibility = OeilD.Visibility = Si(capsules);
        JoieYeux.Visibility = Si(h is Humeur.Contente or Humeur.Fiere);
        SommeilYeux.Visibility = Si(h == Humeur.Endormie);
        // « Réfléchit » : les capsules sont plus haut et un peu plus écartées, le regard cherche en l'air.
        double haut = h == Humeur.Curieuse ? 52 : 58, gauche = h == Humeur.Curieuse ? 53 : 49, droite = h == Humeur.Curieuse ? 83 : 79;
        Canvas.SetTop(OeilG, haut); Canvas.SetTop(OeilD, haut);
        Canvas.SetLeft(OeilG, gauche); Canvas.SetLeft(OeilD, droite);

        // Bouches : neutre n'en a pas, content sourit, encourage sourit doucement, fête rit, réfléchit : trait droit.
        Sourire.Visibility = Si(h == Humeur.Contente);
        PetitSourire.Visibility = Si(h == Humeur.Encourageante);
        BoucheOuverte.Visibility = Si(h == Humeur.Fiere);
        BoucheDroite.Visibility = Si(h == Humeur.Curieuse);

        // Détails.
        Question.Visibility = Si(h == Humeur.Curieuse);
        Zzz.Visibility = Zzz2.Visibility = Si(h == Humeur.Endormie);
        Fete.Visibility = Si(h == Humeur.Fiere);

        // Fête : le noyau est un peu plus gros. Repos : tout est atténué.
        double echelle = h == Humeur.Fiere ? 1.12 : 1;
        Echelle.ScaleX = Echelle.ScaleY = echelle;
        bool repos = h == Humeur.Endormie;
        Corps.Opacity = repos ? 0.7 : 1;
        Orbites.Opacity = repos ? 0.35 : 1;

        if (IsLoaded) Animer();
    }
}



