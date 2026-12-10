using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Revisions.App.Services;

namespace Revisions.App.Controles;

/// <summary>
/// Quadrillage de fond qui réagit au pointeur (même idée que le portfolio de Florian) : les nœuds de la grille
/// sont repoussés du pointeur dans un rayon de 150 px et les lignes proches s'éclaircissent ; tout revient
/// doucement au repos. Un seul élément dessiné d'un bloc (OnRender), pas des centaines de lignes.
/// Rien n'est dessiné sans la ressource « Grille.Ligne » (seuls les thèmes qui la définissent ont une grille) ;
/// rien ne bouge quand Windows ou Atome réduisent les animations ; rien n'est recalculé quand le pointeur est immobile.
/// </summary>
public sealed class GrilleReactive : FrameworkElement
{
    private const double Case = 32;     // côté d'une case, en px
    private const double Rayon = 150;   // rayon d'influence du pointeur
    private const double Poussee = 16;  // déplacement maximal d'un nœud, en px

    private double[] _dx = [], _dy = [];
    private int _colonnes, _lignes;
    private Point? _pointeur;
    private bool _anime;

    public GrilleReactive()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) =>
        {
            // On écoute la fenêtre entière : le pointeur est suivi même quand du contenu recouvre la grille.
            if (Window.GetWindow(this) is { } fenetre)
            {
                fenetre.PreviewMouseMove += PointeurBouge;
                fenetre.MouseLeave += PointeurPart;
            }
        };
        Unloaded += (_, _) =>
        {
            if (Window.GetWindow(this) is { } fenetre)
            {
                fenetre.PreviewMouseMove -= PointeurBouge;
                fenetre.MouseLeave -= PointeurPart;
            }
            Arreter();
        };
    }

    private void PointeurBouge(object sender, MouseEventArgs e)
    {
        if (Mouvement.Reduit || !IsVisible) return;
        _pointeur = e.GetPosition(this);
        Demarrer();
    }

    private void PointeurPart(object sender, MouseEventArgs e)
    {
        _pointeur = null;
        Demarrer(); // retour au repos
    }

    private void Demarrer()
    {
        if (_anime) return;
        _anime = true;
        CompositionTarget.Rendering += Image;
    }

    private void Arreter()
    {
        if (!_anime) return;
        _anime = false;
        CompositionTarget.Rendering -= Image;
    }

    /// <summary>Une image d'animation : rapproche chaque nœud de sa cible. S'arrête dès que tout est au repos.</summary>
    private void Image(object? sender, EventArgs e)
    {
        PreparerTableaux();
        bool bouge = false;
        for (int j = 0; j <= _lignes; j++)
        {
            for (int i = 0; i <= _colonnes; i++)
            {
                int k = j * (_colonnes + 1) + i;
                double cibleX = 0, cibleY = 0;
                if (_pointeur is { } p)
                {
                    double vx = i * Case - p.X, vy = j * Case - p.Y;
                    double d = Math.Sqrt(vx * vx + vy * vy);
                    if (d < Rayon && d > 0.01)
                    {
                        double force = (1 - d / Rayon) * (1 - d / Rayon) * Poussee;
                        cibleX = vx / d * force;
                        cibleY = vy / d * force;
                    }
                }
                double nx = _dx[k] + (cibleX - _dx[k]) * 0.18;
                double ny = _dy[k] + (cibleY - _dy[k]) * 0.18;
                if (Math.Abs(nx) < 0.02 && Math.Abs(ny) < 0.02 && cibleX == 0 && cibleY == 0) nx = ny = 0;
                if (nx != _dx[k] || ny != _dy[k]) bouge = true;
                _dx[k] = nx;
                _dy[k] = ny;
            }
        }
        InvalidateVisual();
        if (!bouge && _pointeur is null) Arreter();
    }

    private void PreparerTableaux()
    {
        int colonnes = (int)Math.Ceiling(ActualWidth / Case), lignes = (int)Math.Ceiling(ActualHeight / Case);
        if (colonnes == _colonnes && lignes == _lignes && _dx.Length > 0) return;
        _colonnes = colonnes;
        _lignes = lignes;
        _dx = new double[(colonnes + 1) * (lignes + 1)];
        _dy = new double[_dx.Length];
    }

    protected override void OnRender(DrawingContext dc)
    {
        // Couleur du thème : sans elle (thèmes sans grille), on ne dessine rien.
        if (TryFindResource("Grille.Ligne") is not SolidColorBrush brosse || ActualWidth < 1 || ActualHeight < 1) return;
        PreparerTableaux();

        var normal = new Pen(brosse, 1);
        // Lignes proches du pointeur : même couleur, jusqu'à trois fois plus opaque.
        var cle = brosse.Color;
        var vive = new Pen(new SolidColorBrush(Color.FromArgb((byte)Math.Min(255, cle.A * 3), cle.R, cle.G, cle.B)), 1);
        normal.Freeze();
        vive.Freeze();

        var geoNormal = new StreamGeometry();
        var geoVive = new StreamGeometry();
        using (var gn = geoNormal.Open())
        using (var gv = geoVive.Open())
        {
            Point Noeud(int i, int j)
            {
                int k = j * (_colonnes + 1) + i;
                return new Point(i * Case + _dx[k], j * Case + _dy[k]);
            }
            bool Proche(Point a, Point b)
            {
                if (_pointeur is not { } p) return false;
                double mx = (a.X + b.X) / 2 - p.X, my = (a.Y + b.Y) / 2 - p.Y;
                return mx * mx + my * my < Rayon * Rayon;
            }
            void Segment(Point a, Point b)
            {
                var g = Proche(a, b) ? gv : gn;
                g.BeginFigure(a, false, false);
                g.LineTo(b, true, false);
            }
            for (int j = 0; j <= _lignes; j++)
                for (int i = 0; i < _colonnes; i++) Segment(Noeud(i, j), Noeud(i + 1, j));
            for (int i = 0; i <= _colonnes; i++)
                for (int j = 0; j < _lignes; j++) Segment(Noeud(i, j), Noeud(i, j + 1));
        }
        geoNormal.Freeze();
        geoVive.Freeze();
        dc.DrawGeometry(null, normal, geoNormal);
        dc.DrawGeometry(null, vive, geoVive);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }
}
