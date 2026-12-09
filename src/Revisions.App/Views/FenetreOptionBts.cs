using Revisions.Core.Mascotte;
using Revisions.Core.Options;

namespace Revisions.App.Views;

/// <summary>
/// Question posée une seule fois, après les autres dialogues du premier lancement : SLAM ou SISR ?
/// Un dialogue d'Atome, avec la mascotte. <see cref="FenetreDialogue.Reponse"/> vaut « SLAM », « SISR »,
/// « Les deux » (« Je ne sais pas encore ») ou « plus-tard ».
/// </summary>
public sealed class FenetreOptionBts() : FenetreDialogue(
    "Tu es en SLAM ou en SISR ?",
    "Atome peut masquer le Bloc 2 de l'autre option pour ne te montrer que ce qui te concerne. " +
    "Rien n'est effacé, et tu pourras changer d'avis à tout moment dans Réglages → Révision.",
    [
        new ChoixDialogue("Plus tard", "plus-tard", Annulation: true),
        new ChoixDialogue("Je ne sais pas encore", OptionBts.LesDeux),
        new ChoixDialogue("SISR", OptionBts.Sisr),
        new ChoixDialogue("SLAM", OptionBts.Slam, Principal: true),
    ],
    Humeur.Contente);
