using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Wpf;
using Revisions.App.Services;

namespace Revisions.App.Controles;

/// <summary>
/// Zone qui affiche du Markdown + LaTeX grâce à WebView2 et à la page locale Web/rendu.html.
/// Le ViewModel fournit un message JSON (propriété <see cref="Message"/>) ; la page le rend sans se recharger.
/// Les clics sur un choix de QCM et les touches utiles reviennent par des commandes.
/// </summary>
public sealed class VueMarkdown : ContentControl
{
    private readonly WebView2 _web = new();
    private bool _pagePrete;

    /// <summary>Mesure du temps d'affichage (de l'arrivée à l'écran jusqu'à la page prête), notée dans le journal.</summary>
    private readonly System.Diagnostics.Stopwatch _chrono = new();

    /// <summary>Seuls les 3 premiers affichages de chaque lancement sont notés (le journal ne doit pas grossir sans fin).</summary>
    private static int _contenusMesures;

    /// <summary>Message JSON à afficher : { "elements": [ { "genre", "markdown", … } ] }.</summary>
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(VueMarkdown),
        new PropertyMetadata(null, (d, _) => ((VueMarkdown)d).Envoyer()));

    /// <summary>Commande appelée avec l'index (int) du choix de QCM cliqué.</summary>
    public static readonly DependencyProperty CommandeChoixProperty = DependencyProperty.Register(
        nameof(CommandeChoix), typeof(ICommand), typeof(VueMarkdown));

    /// <summary>Commande appelée avec la touche (string) pressée dans le contenu.</summary>
    public static readonly DependencyProperty CommandeToucheProperty = DependencyProperty.Register(
        nameof(CommandeTouche), typeof(ICommand), typeof(VueMarkdown));

    /// <summary>Habillage « Fusion » du contenu (carte de révision) : couleurs et polices du design Fusion, au lieu de celles du thème classique.</summary>
    public static readonly DependencyProperty FusionProperty = DependencyProperty.Register(
        nameof(Fusion), typeof(bool), typeof(VueMarkdown), new PropertyMetadata(false));

    /// <summary>
    /// Vrai : la zone prend la hauteur de son contenu (dans la limite de la place disponible, au-delà on fait défiler)
    /// au lieu de remplir toute la place. Utilisé par la carte de révision, pour ne pas laisser de grand vide sous une question courte.
    /// </summary>
    public static readonly DependencyProperty AjusterHauteurProperty = DependencyProperty.Register(
        nameof(AjusterHauteur), typeof(bool), typeof(VueMarkdown),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public bool AjusterHauteur
    {
        get => (bool)GetValue(AjusterHauteurProperty);
        set => SetValue(AjusterHauteurProperty, value);
    }

    /// <summary>Hauteur du contenu rendu (pixels WPF), signalée par la page ; 0 tant qu'elle n'est pas connue.</summary>
    private double _hauteurContenu;

    /// <summary>Hauteur minimale de la zone ajustée, pour qu'elle ne saute pas à chaque carte.</summary>
    private const double HauteurMinimale = 160;

    protected override Size MeasureOverride(Size disponible)
    {
        var taille = base.MeasureOverride(disponible);
        if (!AjusterHauteur || _hauteurContenu <= 0) return taille;
        double voulue = Math.Max(HauteurMinimale, _hauteurContenu);
        return new Size(taille.Width, double.IsInfinity(disponible.Height) ? voulue : Math.Min(voulue, disponible.Height));
    }

    public bool Fusion
    {
        get => (bool)GetValue(FusionProperty);
        set => SetValue(FusionProperty, value);
    }

    public string? Message
    {
        get => (string?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public ICommand? CommandeChoix
    {
        get => (ICommand?)GetValue(CommandeChoixProperty);
        set => SetValue(CommandeChoixProperty, value);
    }

    public ICommand? CommandeTouche
    {
        get => (ICommand?)GetValue(CommandeToucheProperty);
        set => SetValue(CommandeToucheProperty, value);
    }

    public VueMarkdown()
    {
        Content = _web;
        Focusable = false;
        Loaded += async (_, _) => await InitialiserAsync();
        Unloaded += (_, _) =>
        {
            Etat.ThemeChange -= AppliquerTheme;
            // Si la zone a vraiment quitté l'écran (changement d'écran, fenêtre fermée), on libère
            // le navigateur intégré. On vérifie un peu plus tard, car un changement de thème
            // déclenche aussi « Unloaded » puis « Loaded » sans que la zone disparaisse.
            Dispatcher.BeginInvoke(() =>
            {
                if (PresentationSource.FromVisual(this) is null) _web.Dispose();
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        };
    }

    private static EtatApplication Etat => App.Services.GetRequiredService<EtatApplication>();

    private async Task InitialiserAsync()
    {
        Etat.ThemeChange -= AppliquerTheme;
        Etat.ThemeChange += AppliquerTheme;
        if (_web.CoreWebView2 is not null) { AppliquerTheme(); return; }

        _chrono.Restart();
        try
        {
            // Couleur de fond avant le premier affichage : évite un éclair blanc en thème sombre.
            var feuille = Etat.Palette.Feuille;
            var surface = ServiceFusion.Couleur("Surface");
            _web.DefaultBackgroundColor = Fusion
                ? System.Drawing.Color.FromArgb(surface.R, surface.G, surface.B)
                : System.Drawing.Color.FromArgb(feuille.R, feuille.G, feuille.B);
            await _web.EnsureCoreWebView2Async(await ServiceWeb.Environnement);
            var web = _web.CoreWebView2!;
            ServiceWeb.Securiser(web);
            ServiceWeb.AppliquerTheme(web, Etat.EstSombre);
            web.SetVirtualHostNameToFolderMapping(ServiceWeb.HoteApplication, ServiceWeb.DossierWeb,
                Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Deny);

            // La page ne doit jamais naviguer ailleurs que sur elle-même.
            web.NavigationStarting += (_, e) =>
            {
                if (!e.Uri.StartsWith($"https://{ServiceWeb.HoteApplication}/", StringComparison.OrdinalIgnoreCase))
                    e.Cancel = true;
            };
            web.WebMessageReceived += (_, e) => RecevoirMessage(e.WebMessageAsJson);
            web.Navigate($"https://{ServiceWeb.HoteApplication}/rendu.html");
        }
        catch (Exception exception)
        {
            Journal.Erreur("WebView2", exception);
            Content = new TextBlock
            {
                Text = "Impossible d'afficher le contenu : le composant WebView2 de Windows n'a pas démarré.\n" + exception.Message,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(16),
            };
        }
    }

    /// <summary>Transmet le thème à la page : mode clair/sombre, puis les couleurs exactes de la palette.</summary>
    private void AppliquerTheme()
    {
        if (_web.CoreWebView2 is not { } web) return;
        var palette = Etat.Palette;
        ServiceWeb.AppliquerTheme(web, palette.Sombre);
        if (!_pagePrete) return;

        // Les noms sont ceux des variables CSS de Web/app.css : la charte du système de design (Core/Apparence/Charte).
        var c = ServiceTheme.CharteCourante ?? Revisions.Core.Apparence.Charte.Calculer(palette);
        var variables = new Dictionary<string, string>
        {
            ["--fond"] = palette.Feuille.Hex,
            ["--texte"] = c.Texte.Hex,
            ["--discret"] = c.TexteSecondaire.Hex,
            ["--bord"] = c.Bordure.Hex,
            ["--fond-doux"] = c.Surface.Melanger(c.Texte, c.Sombre ? 0.06 : 0.035).Hex,
            ["--accent"] = c.AccentTexte.Hex,
            ["--accent-trait"] = c.AccentTrait.Hex,
            ["--accent-pale"] = c.AccentDoux.Pale.Hex,
            ["--bon"] = c.Succes.Texte.Hex,
            ["--bon-trait"] = c.Succes.Trait.Hex,
            ["--bon-fond"] = c.Succes.Pale.Hex,
            ["--mauvais"] = c.Erreur.Texte.Hex,
            ["--mauvais-trait"] = c.Erreur.Trait.Hex,
            ["--mauvais-fond"] = c.Erreur.Pale.Hex,
            // Taille du texte choisie dans les Réglages (90 à 150 %).
            ["--taille"] = $"{16 * Etat.Reglages.TailleTexte / 100.0:0.#}px".Replace(',', '.'),
            ["--animations"] = Mouvement.Reduit ? "0" : "1",
            ["--fusion"] = Fusion ? "1" : "0",
        };
        if (Fusion) AjouterVariablesFusion(variables);
        web.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "theme", variables }));
    }

    /// <summary>
    /// Habillage Fusion : remplace les couleurs du thème classique par les jetons Fusion (sombre ou clair),
    /// ce qui donne leur look au QCM, à la réponse et à la comparaison de code (voir « html.fusion » dans Web/app.css).
    /// </summary>
    private static void AjouterVariablesFusion(Dictionary<string, string> v)
    {
        v["--fond"] = ServiceFusion.Css("Surface");
        v["--texte"] = ServiceFusion.Css("Texte");
        v["--discret"] = ServiceFusion.Css("Attenue");
        v["--bord"] = ServiceFusion.Css("Bordure");
        v["--fond-doux"] = ServiceFusion.Css("Creux");
        v["--piste"] = ServiceFusion.Css("Piste");
        v["--accent"] = ServiceFusion.Sombre ? "#67E8F9" : ServiceFusion.Css("Accent");
        v["--accent-trait"] = ServiceFusion.Css("Accent");
        v["--accent-pale"] = ServiceFusion.Css("Accent") + "1F"; // 12 % d'opacité
        v["--bon"] = ServiceFusion.Sombre ? "#5EEAD4" : "#0F766E";
        v["--bon-trait"] = ServiceFusion.Css("Ok");
        v["--bon-fond"] = ServiceFusion.Css("Ok") + "1F";
        // Pas de rouge alarme : une mauvaise réponse est en corail doux.
        v["--mauvais"] = ServiceFusion.Css("Corail");
        v["--mauvais-trait"] = ServiceFusion.Css("Corail");
        v["--mauvais-fond"] = ServiceFusion.Css("Corail") + "1A"; // 10 %
    }

    /// <summary>Envoie le message courant à la page (dès qu'elle est prête).</summary>
    private void Envoyer()
    {
        if (_pagePrete && Message is { } message)
            _web.CoreWebView2.PostWebMessageAsJson(message);
    }

    /// <summary>Messages venant de la page : « pret », « choix » (QCM), « touche », « ecouter » (bouton 🔊), « lien ».</summary>
    private void RecevoirMessage(string json)
    {
        using var document = JsonDocument.Parse(json);
        var racine = document.RootElement;
        switch (racine.GetProperty("type").GetString())
        {
            case "pret":
                _pagePrete = true;
                if (_chrono.IsRunning && _contenusMesures++ < 3)
                {
                    _chrono.Stop();
                    Journal.Etape($"Contenu web prêt en {_chrono.ElapsedMilliseconds} ms");
                }
                AppliquerTheme();
                Envoyer();
                break;
            case "hauteur":
                // Pixels CSS = pixels WPF (le zoom de WebView2 suit la mise à l'échelle de Windows).
                _hauteurContenu = racine.GetProperty("hauteur").GetDouble();
                if (AjusterHauteur) InvalidateMeasure();
                break;
            case "choix":
                int index = racine.GetProperty("index").GetInt32();
                if (CommandeChoix?.CanExecute(index) == true) CommandeChoix.Execute(index);
                break;
            case "touche":
                string touche = racine.GetProperty("touche").GetString() ?? "";
                if (CommandeTouche?.CanExecute(touche) == true) CommandeTouche.Execute(touche);
                break;
            case "calculatrice":
                // Ctrl + K tapé dans la carte : la page web garde le clavier, elle nous le relaie.
                (Window.GetWindow(this) as MainWindow)?.RaccourciCalculatrice();
                break;
            case "ecouter":
                // Bouton 🔊 d'une phrase anglaise : lue par la voix naturelle (ou celle de Windows en attendant).
                string phrase = racine.GetProperty("texte").GetString() ?? "";
                string langue = racine.TryGetProperty("langue", out var l) ? l.GetString() ?? "en-GB" : "en-GB";
                // Réplique d'un dialogue : la voix du personnage (féminine ou masculine), choisie d'après tous les noms du dialogue.
                var timbre = Revisions.Core.Voix.Timbre.Feminin;
                if (racine.TryGetProperty("interlocuteur", out var qui) && racine.TryGetProperty("interlocuteurs", out var tous))
                {
                    var timbres = Revisions.Core.Voix.ChoixVoix.AttribuerTimbres(tous.EnumerateArray().Select(n => n.GetString() ?? ""));
                    timbre = timbres.GetValueOrDefault(qui.GetString()?.Trim() ?? "", timbre);
                }
                if (phrase.Trim().Length > 0)
                    _ = App.Services.GetRequiredService<ServiceVoix>().LireAsync(phrase, langue, timbre: timbre);
                break;
            case "dialogue":
                // « Tout écouter » : tout le dialogue, chaque personnage avec sa voix.
                var repliques = racine.GetProperty("repliques").EnumerateArray()
                    .Select(r => (r.GetProperty("nom").GetString() ?? "", r.GetProperty("texte").GetString() ?? ""))
                    .Where(r => r.Item2.Trim().Length > 0).ToList();
                string langueDialogue = racine.TryGetProperty("langue", out var ld) ? ld.GetString() ?? "en-GB" : "en-GB";
                if (repliques.Count > 0)
                    _ = App.Services.GetRequiredService<ServiceVoix>().LireDialogueAsync(repliques, langueDialogue);
                break;
            // « lien » : ignoré volontairement, l'application fonctionne hors ligne.
        }
    }
}
