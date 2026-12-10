using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Revisions.App.Services;
using Revisions.Core.Calculatrice;
using Revisions.Core.Gamification;
using Revisions.Core.TdGroupe;
using Revisions.Data;

namespace Revisions.App.ViewModels;

/// <summary>Étapes de l'écran « TD en groupe ».</summary>
public enum PhaseTd
{
    /// <summary>Créer un TD ou saisir le code d'un camarade.</summary>
    Choix,
    /// <summary>« Prêts ? » : on attend que quelqu'un dise « go » sur Discord.</summary>
    Pret,
    /// <summary>Compte à rebours de 3 secondes (facultatif).</summary>
    CompteARebours,
    /// <summary>« On cherche » : chacun répond de son côté.</summary>
    Recherche,
    /// <summary>« Correction » : vérification case par case, puis correction pas à pas.</summary>
    Correction,
    /// <summary>Récap personnel.</summary>
    Fin,
}

/// <summary>Un thème proposé à la création (un générateur et ses niveaux).</summary>
public sealed record ThemeTd(string Nom, IGenerateurTd Generateur, IReadOnlyList<string> Niveaux, bool DemandeUneSeance);

/// <summary>Une séance de la bibliothèque, proposée pour un TD « séance ».</summary>
public sealed record SeanceTd(string PackId, string Libelle, string Matiere = "");

/// <summary>Une ligne du récap de fin.</summary>
public sealed record LigneRecapTd(string Numero, string Titre, string Issue, IssueExercice Valeur);

/// <summary>
/// Écran « TD en groupe » : chacun sur son PC, tout le monde fait le même TD au même rythme,
/// sans réseau. Le seul lien entre les camarades est le code, dicté à l'oral.
/// Déroulé de chaque exercice : Prêts ? → On cherche → Correction → Exercice suivant.
/// </summary>
public partial class TdGroupeViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly CatalogueTd _catalogue;
    private readonly DepotBibliotheque _bibliotheque;
    private readonly DepotProfil _profil;
    private readonly EtatApplication _etat;
    private readonly DepotTd _depotTd;
    private readonly DepotRevisions _revisions;

    // Réglages gardés le temps que l'application est ouverte (on refait souvent plusieurs TD d'affilée).
    private static int _dernierThemeIndex, _dernierNiveauIndex, _dernierNombre = 6;
    private static bool _dernierCompte, _dernierMinuteur, _dernierHorsCours;

    private Td? _td;
    private int _index;
    private bool _indiceVu;
    private int _etapesVues;
    /// <summary>Étapes de la correction : sous-question (lettre et intitulé), numéro dans cette sous-question, texte.</summary>
    private List<(string Lettre, string Intitule, int Numero, string Texte)> _etapes = [];
    private readonly List<IssueExercice> _issues = [];
    private DispatcherTimer? _timerCompte, _timerMinuteur;
    private TimeSpan _tempsRestant;

    public TdGroupeViewModel(MainViewModel main, CatalogueTd catalogue, DepotBibliotheque bibliotheque, DepotProfil profil, EtatApplication etat,
        DepotTd depotTd, DepotRevisions revisions)
    {
        _main = main;
        _catalogue = catalogue;
        _bibliotheque = bibliotheque;
        _profil = profil;
        _etat = etat;
        _depotTd = depotTd;
        _revisions = revisions;

        Themes =
        [
            new ThemeTd("Matrices (SQ1 Calcul matriciel)", catalogue.Trouver("MAT")!, GenerateurMatrices.NomsNiveaux, false),
            .. catalogue.Generateurs.OfType<GenerateurASujets>().Select(g => new ThemeTd(g.Nom, g, GenerateurASujets.NomsNiveaux, false)),
            new ThemeTd("Une séance de ma bibliothèque", catalogue.Trouver("SEA")!, GenerateurSeance.NomsNiveaux, true),
        ];
        Seances = bibliotheque.ListerSeances(etat.Jour)
            .Where(s => s.NbCartes > 0)
            .Select(s => new SeanceTd(s.PackId, $"{s.Matiere} · {s.Seance}", s.Matiere))
            .ToList();
        _themeChoisi = Themes[Math.Min(_dernierThemeIndex, Themes.Count - 1)];
        _niveauIndex = _dernierNiveauIndex;
        _nombre = _dernierNombre;
        _compteARebours = _dernierCompte;
        _inclureHorsCours = _dernierHorsCours;
        _minuteurActif = _dernierMinuteur;
        _seanceChoisie = Seances.FirstOrDefault();
        InitialiserSolo();
    }

    // ==== Écran de choix ========================================================================

    public IReadOnlyList<ThemeTd> Themes { get; }
    public IReadOnlyList<SeanceTd> Seances { get; }
    public IReadOnlyList<int> NombresPossibles { get; } = Enumerable.Range(3, 10).ToList(); // 3 à 12

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NiveauxDuTheme), nameof(ChoixSeanceVisible), nameof(ChoixHorsCoursVisible))]
    private ThemeTd _themeChoisi;

    public IReadOnlyList<string> NiveauxDuTheme => ThemeChoisi.Niveaux;
    public bool ChoixHorsCoursVisible => ThemeChoisi.Generateur.ProposeHorsCours;
    public bool ChoixSeanceVisible => ThemeChoisi.DemandeUneSeance;

    [ObservableProperty] private int _niveauIndex;
    [ObservableProperty] private int _nombre;
    [ObservableProperty] private SeanceTd? _seanceChoisie;

    /// <summary>Code saisi pour rejoindre un camarade.</summary>
    [ObservableProperty] private string _codeSaisi = "";

    [ObservableProperty] private string? _messageErreur;

    /// <summary>Le code vient d'une version plus récente : on propose d'aller vérifier les mises à jour.</summary>
    [ObservableProperty] private bool _miseAJourConseillee;

    /// <summary>Ajoute les exercices « en plus du cours » (décoché par défaut) ; porté par la version du code.</summary>
    [ObservableProperty] private bool _inclureHorsCours;

    /// <summary>Compte à rebours de 3 secondes avant chaque exercice (désactivé par défaut).</summary>
    [ObservableProperty] private bool _compteARebours;

    /// <summary>Minuteur indicatif par exercice (désactivé par défaut, jamais punitif).</summary>
    [ObservableProperty] private bool _minuteurActif;

    public IReadOnlyList<int> MinutesPossibles { get; } = [3, 5, 8, 10, 15];
    [ObservableProperty] private int _minutesParExercice = 5;

    partial void OnThemeChoisiChanged(ThemeTd value) => _dernierThemeIndex = Themes.ToList().IndexOf(value);
    partial void OnNiveauIndexChanged(int value) { if (value >= 0) _dernierNiveauIndex = value; }
    partial void OnNombreChanged(int value) => _dernierNombre = value;
    partial void OnInclureHorsCoursChanged(bool value) => _dernierHorsCours = value;
    partial void OnCompteAReboursChanged(bool value) => _dernierCompte = value;
    partial void OnMinuteurActifChanged(bool value) => _dernierMinuteur = value;

    /// <summary>Crée un nouveau TD : nouvelle graine, code à dicter aux autres.</summary>
    [RelayCommand]
    private void Creer()
    {
        MessageErreur = null;
        MiseAJourConseillee = false;
        string? packId = null;
        if (ThemeChoisi.DemandeUneSeance)
        {
            if (SeanceChoisie is null) { MessageErreur = "Choisis d'abord une séance."; return; }
            packId = SeanceChoisie.PackId;
        }
        try
        {
            Commencer(_catalogue.Creer(ThemeChoisi.Generateur, Math.Clamp(NiveauIndex + 1, 1, 3), Nombre, CatalogueTd.NouvelleGraine(), packId, InclureHorsCours));
        }
        catch (TdImpossibleException exception)
        {
            MessageErreur = exception.Message;
        }
    }

    /// <summary>Rejoint le TD d'un camarade à partir de son code.</summary>
    [RelayCommand]
    public void Rejoindre()
    {
        var ouverture = _catalogue.Ouvrir(CodeSaisi);
        MessageErreur = ouverture.Erreur;
        MiseAJourConseillee = ouverture.MiseAJourNecessaire;
        if (ouverture.Td is { } td) Commencer(td);
    }

    [RelayCommand]
    private void VerifierMisesAJour() => _main.AllerReglages();

    // ==== TD en cours ===========================================================================

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstChoix), nameof(EstPret), nameof(EstCompte), nameof(EstRecherche),
        nameof(EstCorrection), nameof(EnExercice), nameof(EstFin), nameof(Consigne))]
    private PhaseTd _phase = PhaseTd.Choix;

    public bool EstChoix => Phase == PhaseTd.Choix;
    public bool EstPret => Phase == PhaseTd.Pret;
    public bool EstCompte => Phase == PhaseTd.CompteARebours;
    public bool EstRecherche => Phase == PhaseTd.Recherche;
    public bool EstCorrection => Phase == PhaseTd.Correction;
    public bool EnExercice => Phase is PhaseTd.Recherche or PhaseTd.Correction;
    public bool EstFin => Phase == PhaseTd.Fin;

    [ObservableProperty] private string _code = "";
    [ObservableProperty] private string _empreinte = "";
    [ObservableProperty] private string _titreTd = "";
    [ObservableProperty] private string _avancement = "";
    [ObservableProperty] private double _progression;
    [ObservableProperty] private string _titreExercice = "";
    [ObservableProperty] private string? _messageRendu;
    [ObservableProperty] private int _compteRestant;

    /// <summary>Temps indicatif restant (null si le minuteur est désactivé).</summary>
    [ObservableProperty] private string? _minuteur;

    /// <summary>Petit message après la copie du code ou de la phrase du récap.</summary>
    [ObservableProperty] private string? _confirmation;

    public ObservableCollection<QuestionTdViewModel> Questions { get; } = [];

    /// <summary>Il reste des étapes de correction à dévoiler.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Consigne))]
    private bool _resteDesEtapes;

    /// <summary>« Exercice suivant » : possible quand chaque réponse rédigée a été évaluée par l'étudiant.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Consigne))]
    private bool _peutContinuer;

    [ObservableProperty] private bool _indiceDisponible;
    [ObservableProperty] private bool _notionDisponible;

    /// <summary>Texte du bouton « Exercice suivant » (ou « Voir mon récap » au dernier).</summary>
    public string TexteSuivant => _td is not null && _index >= (_passeCorrection ? _reponses.Count : _td.Exercices.Count) - 1 ? "Voir mon récap" : "Exercice suivant";

    /// <summary>Rappel des touches, en bas de l'écran.</summary>
    public string Consigne => Phase switch
    {
        PhaseTd.Pret => "Quand tout le monde est prêt, quelqu'un dit « go » : Espace ou Entrée pour démarrer.",
        PhaseTd.Recherche => "Tab ou flèches pour passer d'une case à l'autre · Ctrl + Entrée pour vérifier",
        PhaseTd.Correction when ResteDesEtapes => "Espace : étape suivante de la correction",
        PhaseTd.Correction when !PeutContinuer => "Dis si tu avais juste, puis passe à la suite.",
        PhaseTd.Correction => "Entrée : exercice suivant",
        _ => "",
    };

    /// <summary>Levé quand le curseur doit aller dans la première case de saisie.</summary>
    public event Action? SaisieDemandee;

    /// <summary>Levé quand le curseur doit quitter les cases (correction : Espace redevient un raccourci).</summary>
    public event Action? SaisieTerminee;

    private void Commencer(Td td)
    {
        _td = td;
        _index = 0;
        _issues.Clear();
        Code = td.Code;
        Empreinte = td.Empreinte;
        TitreTd = td.Titre;
        _main.NavigationVisible = false;
        Journal.Info("TD en groupe", $"TD {td.Code} ({td.Exercices.Count} exercices, empreinte {td.Empreinte}).");
        AllerAuPret();
    }

    /// <summary>Écran « Prêts ? » avant chaque exercice.</summary>
    private void AllerAuPret()
    {
        ArreterMinuteur();
        Avancement = $"Exercice {_index + 1} / {_td!.Exercices.Count}";
        Progression = (double)_index / _td.Exercices.Count;
        TitreExercice = _td.Exercices[_index].Titre + (_td.Exercices[_index].TypeExamen ? " · type examen" : "");
        Confirmation = null;
        if (EstSolo) { AfficherExercice(); return; } // seul : pas de « Prêts ? », on enchaîne
        Phase = PhaseTd.Pret;
    }

    /// <summary>« Go » : compte à rebours éventuel, puis l'exercice.</summary>
    [RelayCommand]
    private void Partir()
    {
        if (Phase != PhaseTd.Pret) return;
        if (!CompteARebours) { AfficherExercice(); return; }

        CompteRestant = 3;
        Phase = PhaseTd.CompteARebours;
        _timerCompte = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timerCompte.Tick += (_, _) =>
        {
            if (--CompteRestant > 0) return;
            _timerCompte!.Stop();
            AfficherExercice();
        };
        _timerCompte.Start();
    }

    private ExerciceTd Exercice => _td!.Exercices[_index];

    // ==== Calculatrice (exercices de maths) ===================================================

    /// <summary>La calculatrice du panneau latéral (bouton dans la barre du haut).</summary>
    public CalculatriceViewModel Calculatrice => _main.Calculatrice;

    partial void OnPhaseChanged(PhaseTd value) => MettreAJourCalculatrice();

    /// <summary>
    /// Dit à la calculatrice où l'on en est : permise sur un exercice de maths, grisée (avec la raison) si l'exercice
    /// consiste à calculer à la main, absente ailleurs. Quand une grille de réponse est affichée, elle sait la remplir.
    /// </summary>
    internal void MettreAJourCalculatrice()
    {
        var calculatrice = _main.Calculatrice;
        if (_td is null || !EnExercice || _index >= _td.Exercices.Count)
        {
            calculatrice.Definir(EtatCalculatrice.Indisponible);
            return;
        }
        var e = Exercice;
        string? matiere = e.Matiere ?? (_td.Parametres.PackId is { } pack ? Seances.FirstOrDefault(s => s.PackId == pack)?.Matiere : null);
        // Les matrices écrites dans l'énoncé et les questions (A = …, B = …) sont chargées dans la calculatrice.
        // Celles d'un tableau de données sont fournies par l'exercice lui-même (e.Matrices).
        string?[] textes = [e.Enonce, .. e.Questions.Select(q => q.Intitule)];
        var donnees = (e.Matrices ?? []).Select(m =>
            (m.Nom, new MatriceRationnelle(m.Valeur.Lignes, m.Valeur.Colonnes, (i, j) => m.Valeur[i, j]))).ToList();
        if (!RegleCalculatrice.EstMatiereMaths(matiere))
            calculatrice.Definir(EtatCalculatrice.Indisponible);
        else if (e.SansCalculatrice is { } raison)
            calculatrice.Definir(EtatCalculatrice.Desactivee, raison, textes, donnees);
        else
        {
            calculatrice.Definir(EtatCalculatrice.Disponible, enonce: textes, donnees: donnees);
            calculatrice.CopierVersReponse = CopierDansLaReponse;
        }
    }

    /// <summary>Remplit la grille de réponse dont la taille correspond au résultat (la première encore vide). Renvoie le message à afficher.</summary>
    private string? CopierDansLaReponse(Valeur valeur)
    {
        if (Phase != PhaseTd.Recherche) return "La correction est affichée : on ne modifie plus les cases.";
        var grilles = Questions.Where(q => q.EstGrille && q.Modifiable).ToList();
        if (grilles.Count == 0) return "Cet exercice n'a pas de grille à remplir : note ta réponse comme demandé.";

        var (lignes, colonnes) = valeur switch
        {
            ValeurMatrice m => (m.Matrice.Lignes, m.Matrice.Colonnes),
            _ => (1, 1),
        };
        string decrit = valeur is ValeurMatrice ? $"une matrice {lignes}×{colonnes}" : "un nombre";

        // Une liste de valeurs (une par tâche ou par sommet) s'affiche en colonne : même cases, même ordre, donc 1×n et n×1 vont ensemble.
        bool Convient(QuestionTdViewModel q) =>
            q.Cases.Count == lignes * colonnes
            && ((q.Lignes == lignes && q.Colonnes == colonnes) || (q.Lignes == colonnes && q.Colonnes == lignes && (lignes == 1 || colonnes == 1)));
        var possibles = grilles.Where(Convient).ToList();
        if (possibles.Count == 0)
        {
            string tailles = string.Join(" ou ", grilles.Select(q => $"{q.Lignes}×{q.Colonnes}").Distinct());
            return $"Ce résultat est {decrit}, mais la grille de réponse de cet exercice fait {tailles} : les tailles ne correspondent pas.";
        }

        var valeurs = new List<string>();
        foreach (var r in valeur is ValeurMatrice mat
                     ? Enumerable.Range(0, lignes * colonnes).Select(k => (Rationnel?)mat.Matrice[k / colonnes, k % colonnes])
                     : [(valeur as Nombre)?.Exact])
        {
            if (r is not { EstEntier: true } entier || entier.Numerateur > int.MaxValue || entier.Numerateur < int.MinValue)
                return "Ce résultat n'est pas un nombre entier (fraction ou valeur approchée) : les grilles de réponse attendent des entiers.";
            valeurs.Add(entier.Numerateur.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        var cible = possibles.FirstOrDefault(q => q.Cases.All(c => string.IsNullOrWhiteSpace(c.Valeur))) ?? possibles[0];
        for (int i = 0; i < valeurs.Count; i++) cible.Cases[i].Valeur = valeurs[i];
        return $"Copié dans la réponse {cible.Lettre}";
    }

    private void AfficherExercice()
    {
        var exercice = Exercice;
        MettreAJourCalculatrice();
        _indiceVu = false;
        _etapesVues = 0;
        Questions.Clear();
        foreach (var q in exercice.Questions)
        {
            var vm = new QuestionTdViewModel(q);
            vm.AutoEvaluee += () => PeutContinuer = Questions.All(x => x.Juste is not null);
            Questions.Add(vm);
        }
        IndiceDisponible = true;
        NotionDisponible = exercice.SectionId is { } s && _bibliotheque.PackDeLaSection(s) is not null;
        ResteDesEtapes = false;
        PeutContinuer = false;
        OnPropertyChanged(nameof(TexteSuivant));
        Phase = PhaseTd.Recherche;
        Rendre(defilerEnBas: false);
        DemarrerMinuteur();
        Application.Current.Dispatcher.BeginInvoke(() => SaisieDemandee?.Invoke(), DispatcherPriority.Input);
    }

    /// <summary>Affiche un rappel de méthode (compté dans le récap : « avec indice »).</summary>
    [RelayCommand]
    private void Indice()
    {
        if (!EnExercice || _indiceVu) return;
        _indiceVu = true;
        IndiceDisponible = false;
        Rendre(defilerEnBas: true);
    }

    /// <summary>Vérification automatique, puis passage à la correction pas à pas.</summary>
    [RelayCommand]
    public void Verifier()
    {
        if (Phase != PhaseTd.Recherche) return;
        if (EnExamen && !_passeCorrection) { ValiderSansCorriger(); return; }
        foreach (var q in Questions) q.Verifier();
        ArreterMinuteur();

        // Toutes les étapes de correction, sous-question après sous-question ; la numérotation repart à 1 pour chacune.
        _etapes = [];
        foreach (var q in Exercice.Questions)
            for (int k = 0; k < q.Correction.Count; k++)
                _etapes.Add((q.Lettre, q.Intitule, k + 1, q.Correction[k]));
        _etapesVues = 0;
        ResteDesEtapes = _etapes.Count > 0;
        PeutContinuer = Questions.All(q => q.Juste is not null);
        Phase = PhaseTd.Correction;
        Rendre(defilerEnBas: false);
        SaisieTerminee?.Invoke();
    }

    /// <summary>Dévoile l'étape suivante de la correction, comme un prof au tableau.</summary>
    [RelayCommand]
    private void EtapeSuivante()
    {
        if (Phase != PhaseTd.Correction || !ResteDesEtapes) return;
        _etapesVues++;
        ResteDesEtapes = _etapesVues < _etapes.Count;
        Rendre(defilerEnBas: true);
    }

    /// <summary>Dévoile toute la correction d'un coup.</summary>
    [RelayCommand]
    private void ToutVoir()
    {
        if (Phase != PhaseTd.Correction) return;
        _etapesVues = _etapes.Count;
        ResteDesEtapes = false;
        Rendre(defilerEnBas: true);
    }

    [RelayCommand]
    private void RevoirNotion()
    {
        if (_td is not null && Exercice.SectionId is { } section) _main.RevoirLaNotion(section);
    }

    /// <summary>Exercice suivant (ou récap après le dernier).</summary>
    [RelayCommand]
    private void ExerciceSuivant()
    {
        if (Phase != PhaseTd.Correction || !PeutContinuer) return;
        _issues.Add(IssueDeLExercice());
        _index++;
        if (_passeCorrection) { if (_index < _reponses.Count) AfficherCorrectionSauvee(); else Terminer(); }
        else if (_index < _td!.Exercices.Count) AllerAuPret();
        else Terminer();
    }

    private IssueExercice IssueDeLExercice() =>
        Questions.All(q => q.Juste == true)
            ? (_indiceVu ? IssueExercice.AvecIndice : IssueExercice.PremierCoup)
            : IssueExercice.PasEncore;

    /// <summary>Quitter en cours de route : les exercices faits comptent quand même (jamais de punition).</summary>
    [RelayCommand]
    private void Quitter()
    {
        // Des réponses sont en cours de saisie sur cet exercice : on demande avant de les perdre (et seulement dans ce cas).
        if (Phase == PhaseTd.Recherche && Questions.Any(q => q.Modifiable && q.ADejaRepondu)
            && !Views.ServiceDialogue.Confirmer("Quitter le TD ?",
                "Tu as commencé à répondre à cet exercice : ce que tu as écrit ici ne sera pas gardé. Les exercices déjà terminés comptent quand même.",
                "Quitter", "Continuer le TD"))
            return;
        ArreterMinuteur();
        _timerCompte?.Stop();
        // Examen en cours : on corrige ce qui a déjà été validé.
        if (EnExamen && !_passeCorrection && _reponses.Count > 0) { CommencerPasseCorrection(); return; }
        if (Phase == PhaseTd.Correction && PeutContinuer) _issues.Add(IssueDeLExercice());
        if (_issues.Count > 0) Terminer();
        else RevenirAuChoix();
    }

    // ==== Fin ===================================================================================

    public ObservableCollection<LigneRecapTd> Recap { get; } = [];
    [ObservableProperty] private string _phraseRecap = "";
    [ObservableProperty] private string _texteXp = "";

    /// <summary>« TD terminé, bravo ! » s'il y a au moins une réussite ; sinon simplement « TD terminé » (jamais de faux bravo).</summary>
    [ObservableProperty] private string _titreFin = "TD terminé";

    /// <summary>« · » entre le titre et le code, seulement quand il y a un code (TD à plusieurs).</summary>
    public string SeparateurCode => string.IsNullOrEmpty(Code) ? "" : "·";

    partial void OnCodeChanged(string value) => OnPropertyChanged(nameof(SeparateurCode));

    private void Terminer()
    {
        ArreterMinuteur();
        Recap.Clear();
        for (int i = 0; i < _issues.Count; i++)
        {
            string issue = _issues[i] switch
            {
                IssueExercice.PremierCoup => "Réussi du premier coup",
                IssueExercice.AvecIndice => "Réussi avec l'indice",
                _ => "À retravailler",
            };
            Recap.Add(new LigneRecapTd($"{i + 1}.", _td!.Exercices[i].Titre, issue, _issues[i]));
        }
        PhraseRecap = RecapTd.Phrase(_issues);
        TitreFin = _issues.Any(i => i is IssueExercice.PremierCoup or IssueExercice.AvecIndice) ? "TD terminé, bravo !" : "TD terminé";
        int xp = RecapTd.Xp(_issues);
        int niveauAvant = Niveaux.NiveauPour(_profil.XpTotal());
        _profil.AjouterXp(xp); // l'XP habituelle ; le planning FSRS des cartes n'est pas touché
        int niveauApres = Niveaux.NiveauPour(_profil.XpTotal());
        TexteXp = $"+{xp} XP" + (niveauApres > niveauAvant ? $" · niveau {niveauApres} atteint !" : "");
        if (EstSolo) TerminerSolo();
        Progression = 1;
        Confirmation = null;
        _main.NavigationVisible = true;
        Phase = PhaseTd.Fin;
    }

    /// <summary>Retour à l'écran de choix (refaire un TD).</summary>
    [RelayCommand]
    private void RevenirAuChoix()
    {
        OublierSolo();
        _td = null;
        Questions.Clear();
        CodeSaisi = "";
        MessageErreur = null;
        _main.NavigationVisible = true;
        Phase = PhaseTd.Choix;
    }

    [RelayCommand]
    private void CopierCode() => Copier(Code, "Code copié : colle-le sur Discord.");

    [RelayCommand]
    private void CopierPhrase() => Copier(PhraseRecap, "Phrase copiée.");

    private void Copier(string texte, string message)
    {
        try
        {
            Clipboard.SetText(texte);
            Confirmation = message;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirmation = "Le presse-papiers est occupé, réessaie dans un instant.";
        }
    }

#if DEBUG
    /// <summary>
    /// Outil de développement (« --ecran=td:CODE » ou « td:CODE:demo ») : rejoint le TD et va jusqu'au
    /// premier exercice avec une matrice. En mode « demo », remplit la grille (une case fausse) et vérifie.
    /// </summary>
    public void DemonstrationDev(string argument)
    {
        // « td:solo:MAT » : TD solo de 15 min sur ce thème ; « td:solo:MAT:Produit » sur une notion ; « :examen » corrige à la fin.
        if (argument.StartsWith("solo"))
        {
            string[] options = argument.Split(':');
            string prefixe = options.Length > 1 ? options[1] : "GRA";
            DomaineChoisi = Domaines.First(d => d.Themes.Any(t => t.Generateur?.Prefixe == prefixe));
            ThemeSoloChoisi = ThemesDuDomaine.FirstOrDefault(t => t.Generateur?.Prefixe == prefixe) ?? ThemesDuDomaine[0];
            NotionChoisie = options.Length > 2 && options[2] != "examen" ? NotionsDuTheme.FirstOrDefault(n => n.Cles?.Contains(options[2]) == true) ?? NotionsDuTheme[0] : NotionsDuTheme[0];
            SeulementLu = false;
            DureeChoisie = Durees[0];
            CorrectionALaFin = options.Contains("examen");
            CreerSolo();
            return;
        }
        string[] morceaux = argument.Split(':');
        CodeSaisi = morceaux[0];
        Rejoindre();
        if (_td is null) return;
        _index = Math.Max(0, _td.Exercices.ToList().FindIndex(e => e.Questions.Any(q => q.Attendu is ReponseMatrice)));
        AllerAuPret();
        AfficherExercice();
        if (morceaux.Length < 2 || morceaux[1] != "demo") return;
        foreach (var q in Questions)
        {
            if (q.Question.Attendu is ReponseMatrice m)
            {
                var valeurs = m.Valeur.Coefficients().ToList();
                for (int i = 0; i < q.Cases.Count; i++) q.Cases[i].Valeur = (i == 1 ? valeurs[i] + 1 : valeurs[i]).ToString();
            }
            q.Choisir(0);
        }
        Verifier();
        EtapeSuivante();
        EtapeSuivante();
    }
#endif

    // ==== Clavier ===============================================================================

    /// <summary>
    /// Raccourcis (hors des cases de saisie) : Espace = go / étape suivante ; Entrée = suite logique ; I = indice.
    /// Renvoie vrai si la touche a servi.
    /// </summary>
    public bool Touche(string touche)
    {
        switch (Phase, touche)
        {
            case (PhaseTd.Pret, " " or "Enter"):
                Partir();
                return true;
            case (PhaseTd.Recherche, "Enter"):
                Verifier();
                return true;
            case (PhaseTd.Recherche or PhaseTd.Correction, "i"):
                Indice();
                return true;
            case (PhaseTd.Correction, " "):
                EtapeSuivante();
                return true;
            case (PhaseTd.Correction, "Enter"):
                if (ResteDesEtapes) EtapeSuivante();
                else ExerciceSuivant();
                return true;
            default:
                return false;
        }
    }

    // ==== Minuteur indicatif ====================================================================

    private void DemarrerMinuteur()
    {
        ArreterMinuteur();
        if (!MinuteurActif || EstSolo) { Minuteur = null; return; }
        _tempsRestant = TimeSpan.FromMinutes(MinutesParExercice);
        Minuteur = Format(_tempsRestant);
        _timerMinuteur = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timerMinuteur.Tick += (_, _) =>
        {
            _tempsRestant -= TimeSpan.FromSeconds(1);
            if (_tempsRestant > TimeSpan.Zero) { Minuteur = Format(_tempsRestant); return; }
            // Rien ne se passe à la fin : c'est seulement un repère.
            Minuteur = "Temps indicatif écoulé : prenez le temps qu'il faut.";
            _timerMinuteur!.Stop();
        };
        _timerMinuteur.Start();
    }

    private static string Format(TimeSpan t) => $"Temps indicatif : {(int)t.TotalMinutes}:{t.Seconds:00}";

    private void ArreterMinuteur()
    {
        _timerMinuteur?.Stop();
        _timerMinuteur = null;
        if (Phase != PhaseTd.Correction) Minuteur = null;
    }

    // ==== Rendu (WebView2 : Markdown + LaTeX) ===================================================

    private void Rendre(bool defilerEnBas)
    {
        var exercice = Exercice;
        var elements = new List<object> { new { genre = "question", markdown = exercice.Enonce } };
        if (exercice.TypeExamen)
            elements.Insert(0, new { genre = "etiquette", markdown = "Type examen · même déroulé qu'un exercice des sujets officiels du BTS SIO" });
        foreach (var q in exercice.Questions)
        {
            string texte = $"**{q.Lettre})** {q.Intitule}";
            // Propositions avec formules (QCM d'un pack) : affichées ici, bien rendues, en plus des boutons.
            if (q.Attendu is ReponseChoix c && c.Choix.Any(x => x.Contains('$') || x.Contains('`')))
                texte += "\n\n" + string.Join("\n", c.Choix.Select((x, i) => $"- **{(char)('A' + i)}.** {x}"));
            elements.Add(new { genre = "sousquestion", markdown = texte });
        }
        if (_indiceVu) elements.Add(new { genre = "indice", markdown = "**Rappel de méthode.** " + exercice.Indice });
        if (Phase == PhaseTd.Correction)
        {
            elements.Add(new { genre = "etiquette", markdown = "Correction" });
            for (int i = 0; i < _etapesVues; i++)
            {
                var etape = _etapes[i];
                // Début d'une sous-question : un intertitre « a) … » sépare nettement sa correction de la précédente.
                if (etape.Numero == 1)
                    elements.Add(new { genre = "partie", markdown = $"**{etape.Lettre})** {etape.Intitule}" });
                elements.Add(new { genre = "etape", index = etape.Numero, markdown = etape.Texte });
            }
        }
        MessageRendu = JsonSerializer.Serialize(new { elements, defiler = defilerEnBas ? "bas" : "haut" });
    }
}
