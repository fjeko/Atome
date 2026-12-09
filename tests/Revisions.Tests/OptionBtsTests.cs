using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using Revisions.Core.Modeles;
using Revisions.Core.Options;
using Revisions.Data;

namespace Revisions.Tests;

/// <summary>Option du BTS SIO : détection du Bloc 2 SLAM / SISR, filtrage, et masquage sans perte de progression.</summary>
public sealed class OptionBtsTests : IDisposable
{
    private static readonly DateOnly Jour = new(2026, 12, 9);
    private const string MatiereSlam = "Bloc 2 – SLAM : conception et développement d'applications";
    private const string MatiereSisr = "Bloc 2 – SISR : solutions d'infrastructure, systèmes et réseaux";

    // ---- Règle (Core) ----

    [Theory]
    [InlineData("libre-b2-x", "Autre", true, false)]
    [InlineData("perso-1", MatiereSlam, true, false)]
    [InlineData("libre-sisr-x", "Autre", false, true)]
    [InlineData("perso-2", "Bloc 2 SISR réseaux", false, true)]
    [InlineData("perso-3", "bloc 2 slam", true, false)]          // casse ignorée
    [InlineData("libre-maths-s03", "Mathématiques", false, false)]
    [InlineData("libre-b1-x", "Bloc 1 – Support", false, false)]
    public void Detection_du_bloc_2(string id, string matiere, bool slam, bool sisr)
    {
        Assert.Equal(slam, OptionBts.EstBloc2Slam(id, matiere));
        Assert.Equal(sisr, OptionBts.EstBloc2Sisr(id, matiere));
    }

    [Theory]
    [InlineData("SLAM", "libre-sisr-x", "Autre", true)]     // SLAM masque le Bloc 2 SISR
    [InlineData("SLAM", "libre-b2-x", "Autre", false)]
    [InlineData("SISR", "libre-b2-x", "Autre", true)]       // SISR masque le Bloc 2 SLAM
    [InlineData("SISR", "libre-sisr-x", "Autre", false)]
    [InlineData("SLAM", "libre-maths-s03", "Maths", false)] // le reste n'est jamais masqué
    [InlineData("SISR", "libre-maths-s03", "Maths", false)]
    [InlineData("Les deux", "libre-b2-x", "Autre", false)]
    [InlineData("Les deux", "libre-sisr-x", "Autre", false)]
    [InlineData(null, "libre-b2-x", "Autre", false)]
    [InlineData(null, "libre-sisr-x", "Autre", false)]
    [InlineData("n'importe quoi", "libre-sisr-x", "Autre", false)]
    [InlineData("SLAM", "perso", "SLAM et SISR", false)]    // se réclame des deux : jamais masqué
    public void Filtrage_selon_l_option(string? option, string id, string matiere, bool masque) =>
        Assert.Equal(masque, OptionBts.EstMasque(option, id, matiere));

    [Fact]
    public void Normaliser_ne_garde_que_les_valeurs_connues()
    {
        Assert.Equal("SLAM", OptionBts.Normaliser("SLAM"));
        Assert.Equal("Les deux", OptionBts.Normaliser("Les deux"));
        Assert.Null(OptionBts.Normaliser("slam"));
        Assert.Null(OptionBts.Normaliser(null));
    }

    // ---- Persistance et masquage (Data) ----

    private readonly string _dossier = Path.Combine(Path.GetTempPath(), "revisions-option-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    public OptionBtsTests() => Directory.CreateDirectory(_dossier);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dossier, recursive: true);
    }

    private BaseDeDonnees BaseAvecTroisPacks()
    {
        var bdd = new BaseDeDonnees(Path.Combine(_dossier, "t.db"));
        var importateur = new ImportateurPacks(bdd, _horloge);
        void Pack(string id, string matiere) => importateur.ImporterFichier(
            Path.Combine(_dossier, id + ".json").Ecrire(PackExemple.Json.Replace("maths-sq1-s03", id)
                .Replace("Mathématiques pour l'informatique", matiere)), null);
        Pack("libre-b2-s1", MatiereSlam);
        Pack("libre-sisr-s1", MatiereSisr);
        Pack("libre-maths-s03", "Maths");
        using var c = bdd.Ouvrir();
        c.Execute("UPDATE etat_carte SET stabilite = 5, repetitions = 2");   // de la progression à conserver
        return bdd;
    }

    private static List<string> Ids(BaseDeDonnees bdd) => new DepotBibliotheque(bdd).ListerSeances(Jour).Select(s => s.PackId).Order().ToList();

    private static void Choisir(BaseDeDonnees bdd, string? option)
    {
        var profil = new DepotProfil(bdd);
        var r = profil.ChargerReglages();
        r.Option = option;
        profil.EnregistrerReglages(r);
        new DepotOption(bdd).Appliquer();
    }

    [Fact]
    public void L_option_est_enregistree_comme_les_autres_reglages()
    {
        var bdd = BaseAvecTroisPacks();
        Assert.Null(new DepotProfil(bdd).ChargerReglages().Option);
        Choisir(bdd, "SISR");
        Assert.Equal("SISR", new DepotProfil(bdd).ChargerReglages().Option);
    }

    [Fact]
    public void Changer_d_option_masque_et_restaure_sans_rien_perdre()
    {
        var bdd = BaseAvecTroisPacks();
        Assert.Equal(["libre-b2-s1", "libre-maths-s03", "libre-sisr-s1"], Ids(bdd));

        Choisir(bdd, "SLAM");
        Assert.Equal(["libre-b2-s1", "libre-maths-s03"], Ids(bdd));
        Choisir(bdd, "SISR");
        Assert.Equal(["libre-maths-s03", "libre-sisr-s1"], Ids(bdd));
        // Cartes à l'écart des sessions (archivee = 3), mais progression intacte.
        using (var c = bdd.Ouvrir())
        {
            Assert.Equal(0, c.ExecuteScalar<long>("SELECT COUNT(*) FROM carte WHERE pack_id = 'libre-b2-s1' AND archivee <> 3"));
            Assert.Equal(c.ExecuteScalar<long>("SELECT COUNT(*) FROM carte"),
                c.ExecuteScalar<long>("SELECT COUNT(*) FROM etat_carte WHERE stabilite = 5 AND repetitions = 2"));
        }
        Choisir(bdd, "Les deux");
        Assert.Equal(["libre-b2-s1", "libre-maths-s03", "libre-sisr-s1"], Ids(bdd));
        using var c2 = bdd.Ouvrir();
        Assert.Equal(0, c2.ExecuteScalar<long>("SELECT COUNT(*) FROM carte WHERE archivee <> 0"));
        Assert.Equal(0, c2.ExecuteScalar<long>("SELECT COUNT(*) FROM pack WHERE masque_option <> 0"));
    }

    [Fact]
    public void Une_reimportation_remasque_le_pack()
    {
        var bdd = BaseAvecTroisPacks();
        Choisir(bdd, "SLAM");
        var importateur = new ImportateurPacks(bdd, _horloge);
        // Même pack, contenu modifié : l'import remet les cartes à 0, l'option doit les remasquer.
        importateur.ImporterFichier(Path.Combine(_dossier, "libre-sisr-s1.json").Ecrire(
            PackExemple.Json.Replace("maths-sq1-s03", "libre-sisr-s1").Replace("Mathématiques pour l'informatique", MatiereSisr) + " "), null);
        using var c = bdd.Ouvrir();
        Assert.Equal(0, c.ExecuteScalar<long>("SELECT COUNT(*) FROM carte WHERE pack_id = 'libre-sisr-s1' AND archivee = 0"));
        Assert.Equal(["libre-b2-s1", "libre-maths-s03"], Ids(bdd));
    }

    [Fact]
    public void Une_collection_masquee_reste_masquee_apres_le_retour_de_l_option()
    {
        var bdd = BaseAvecTroisPacks();
        Choisir(bdd, "SLAM");
        new DepotCollections(bdd).DefinirVisible("libres", false, Jour, imposerUneVisible: false);
        Choisir(bdd, "Les deux");
        using var c = bdd.Ouvrir();
        Assert.Equal(0, c.ExecuteScalar<long>("SELECT COUNT(*) FROM carte WHERE archivee = 0"));
        Assert.Empty(Ids(bdd));
    }
}
