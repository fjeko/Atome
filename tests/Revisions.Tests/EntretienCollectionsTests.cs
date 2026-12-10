using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using Revisions.Core.Bibliotheque;
using Revisions.Core.Collections;
using Revisions.Data;

namespace Revisions.Tests;

/// <summary>Noms des collections, anglais A1 → C1 à part, nettoyage des anciennes séances libres.</summary>
public sealed class EntretienCollectionsTests : IDisposable
{
    private static readonly DateOnly Jour = new(2026, 12, 10);
    private readonly string _dossier = Path.Combine(Path.GetTempPath(), "revisions-entretien-" + Guid.NewGuid().ToString("N"));
    private readonly string _livres;
    private readonly BaseDeDonnees _base;
    private readonly ImportateurPacks _importateur;
    private readonly EntretienCollections _entretien;
    private readonly DepotCollections _collections;
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    public EntretienCollectionsTests()
    {
        _livres = Path.Combine(_dossier, "livres");
        Directory.CreateDirectory(_livres);
        _base = new BaseDeDonnees(Path.Combine(_dossier, "test.db"));
        _importateur = new ImportateurPacks(_base, _horloge);
        _entretien = new EntretienCollections(_base);
        _collections = new DepotCollections(_base);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dossier, recursive: true);
    }

    private string Pack(string dossier, string id, string matiere, string bloc)
    {
        Directory.CreateDirectory(dossier);
        string json = PackExemple.Json.Replace("maths-sq1-s03", id)
            .Replace("Mathématiques pour l'informatique", matiere).Replace("Bloc 6", bloc);
        return Path.Combine(dossier, id + ".json").Ecrire(json);
    }

    private string Importer(string id, string matiere, string bloc)
    {
        string f = Pack(_livres, id, matiere, bloc);
        _importateur.ImporterFichier(f, null);
        return f;
    }

    private long Compter(string table, string? ou = null)
    {
        using var c = _base.Ouvrir();
        return c.ExecuteScalar<long>($"SELECT COUNT(*) FROM {table}" + (ou is null ? "" : " WHERE " + ou));
    }

    // ---- 1 : noms affichés ------------------------------------------------------------------

    [Fact]
    public void Noms_des_collections_sont_les_trois_nouveaux()
    {
        Assert.Equal("Cours BTS SIO", Collections.NomParDefaut(Collections.Libres));
        Assert.Equal("Cours d'anglais A1 → C1", Collections.NomParDefaut(Collections.Anglais));
        Assert.Equal("Pack perso", Collections.NomParDefaut(Collections.MesPacks));
    }

    [Fact]
    public void Une_ancienne_base_prend_les_nouveaux_noms_sans_changer_les_cles()
    {
        Importer("libre-a", "Algo", "Bloc 3");
        Importer("en-a1-u01", "Anglais", "Langue");
        _importateur.ImporterFichier(Pack(Path.Combine(_dossier, "perso"), "perso-1", "Algo", "Bloc 3"), null);
        using (var c = _base.Ouvrir())
            c.Execute("UPDATE collection SET nom = CASE cle WHEN 'libres' THEN 'Cours libres' WHEN 'anglais' THEN 'Anglais' ELSE 'Mes packs' END");

        _entretien.Appliquer(_livres);

        var noms = _collections.Lister().ToDictionary(c => c.Cle, c => c.Nom);
        Assert.Equal("Cours BTS SIO", noms["libres"]);
        Assert.Equal("Cours d'anglais A1 → C1", noms["anglais"]);
        Assert.Equal("Pack perso", noms["mes-packs"]);
    }

    [Fact]
    public void Pack_perso_absent_de_la_liste_quand_il_n_y_a_aucun_pack_perso()
    {
        Importer("libre-a", "Algo", "Bloc 3");
        using (var c = _base.Ouvrir())
            c.Execute("INSERT OR IGNORE INTO collection (cle, nom) VALUES ('mes-packs', 'Pack perso')");
        Assert.DoesNotContain(_collections.Lister(), c => c.Cle == Collections.MesPacks);

        _importateur.ImporterFichier(Pack(Path.Combine(_dossier, "perso"), "perso-1", "Algo", "Bloc 3"), null);
        Assert.Contains(_collections.Lister(), c => c.Cle == Collections.MesPacks);
    }

    // ---- 2 : tuile d'anglais séparée ----------------------------------------------------------

    private List<NoeudBibliotheque> TuilesAnglais() =>
        ArbreBibliotheque.Construire(new DepotBibliotheque(_base).ListerSeances(Jour)).Enfants
            .Where(n => n.Titre.StartsWith("Anglais", StringComparison.Ordinal)).ToList();

    [Fact]
    public void Anglais_general_et_anglais_du_BTS_ont_chacun_leur_tuile()
    {
        Importer("libre-ang-b2-s01", "Anglais", "Bloc 5");
        Importer("en-a1-u01", "Anglais", "Langue");   // le pack déclare « Anglais » : l'importateur le range à part

        var tuiles = TuilesAnglais();
        Assert.Equal(2, tuiles.Count);
        Assert.Equal(["libre-ang-b2-s01"], tuiles.Single(t => t.Titre == "Anglais").ToutesLesSeances().Select(s => s.PackId));
        Assert.Equal(["en-a1-u01"], tuiles.Single(t => t.Titre == Collections.MatiereAnglais).ToutesLesSeances().Select(s => s.PackId));
    }

    [Fact]
    public void Masquer_la_collection_anglais_ne_touche_pas_a_l_anglais_du_BTS()
    {
        Importer("libre-ang-b2-s01", "Anglais", "Bloc 5");
        Importer("en-a1-u01", "Anglais", "Langue");

        _collections.DefinirVisible(Collections.Anglais, false, Jour);

        var tuiles = TuilesAnglais();
        Assert.Equal("Anglais", Assert.Single(tuiles).Titre);
        Assert.Equal(1, Assert.Single(tuiles).NbSeances);
    }

    [Fact]
    public void Une_ancienne_base_a_l_anglais_melange_est_separee_au_demarrage()
    {
        Importer("libre-ang-b2-s01", "Anglais", "Bloc 5");
        Importer("en-a1-u01", "Anglais", "Langue");
        using (var c = _base.Ouvrir())   // état d'avant : tout dans « Anglais », rangé dans le bloc « Langue »
        {
            c.Execute("UPDATE pack SET matiere_id = (SELECT id FROM matiere WHERE nom = 'Anglais')");
            c.Execute("UPDATE matiere SET bloc = 'Langue' WHERE nom = 'Anglais'");
        }
        Assert.Single(TuilesAnglais());

        _entretien.SeparerAnglais();

        Assert.Equal(2, TuilesAnglais().Count);
        Assert.Equal("Bloc 5", TuilesAnglais().Single(t => t.Titre == "Anglais").Etiquette);
    }

    // ---- 3 : nettoyage des anciennes séances libres ----------------------------------------------

    [Fact]
    public void Retire_les_packs_libres_qui_ne_sont_plus_livres_avec_leurs_cartes_et_leur_etat()
    {
        Importer("libre-garde", "Algo", "Bloc 3");
        string ancien = Pack(Path.Combine(_dossier, "ancien"), "libre-ang-a2-s07", "Anglais général", "Anglais");
        _importateur.ImporterFichier(ancien, null);
        using (var c = _base.Ouvrir())   // une note d'historique sur la carte de l'ancien pack
            c.Execute("INSERT INTO revision (carte_id, date_heure, jour, note, etait_due) SELECT id, '2026-12-01T10:00:00Z', '2026-12-01', 3, 1 FROM carte WHERE pack_id = 'libre-ang-a2-s07'");
        Assert.True(Compter("carte", "pack_id = 'libre-ang-a2-s07'") > 0);

        int retires = _entretien.RetirerLibresObsoletes(_livres);

        Assert.Equal(1, retires);
        Assert.Equal(0, Compter("pack", "id = 'libre-ang-a2-s07'"));
        Assert.Equal(0, Compter("carte", "pack_id = 'libre-ang-a2-s07'"));
        Assert.Equal(0, Compter("section", "pack_id = 'libre-ang-a2-s07'"));
        Assert.Equal(0, Compter("revision"));
        Assert.Equal(1, Compter("pack", "id = 'libre-garde'"));
        Assert.True(Compter("carte", "pack_id = 'libre-garde'") > 0);
        Assert.Equal(Compter("carte"), Compter("etat_carte"));
    }

    [Fact]
    public void Ne_touche_ni_aux_packs_perso_ni_a_l_anglais()
    {
        Importer("libre-garde", "Algo", "Bloc 3");
        _importateur.ImporterFichier(Pack(Path.Combine(_dossier, "perso"), "perso-1", "Algo", "Bloc 3"), null);
        _importateur.ImporterFichier(Pack(Path.Combine(_dossier, "ang"), "en-a1-u01", "Anglais", "Langue"), null);

        Assert.Equal(0, _entretien.RetirerLibresObsoletes(_livres));
        Assert.Equal(3, Compter("pack"));
    }

    [Fact]
    public void Garde_fou_dossier_introuvable_ou_vide_ou_illisible_rien_n_est_retire()
    {
        Importer("libre-garde", "Algo", "Bloc 3");
        long avant = Compter("pack");
        string vide = Path.Combine(_dossier, "vide");
        Directory.CreateDirectory(vide);
        string casse = Path.Combine(_dossier, "casse");
        Directory.CreateDirectory(casse);
        File.WriteAllText(Path.Combine(casse, "x.json"), "{ pas du json");

        Assert.Equal(0, _entretien.RetirerLibresObsoletes(null));
        Assert.Equal(0, _entretien.RetirerLibresObsoletes(Path.Combine(_dossier, "nexiste-pas")));
        Assert.Equal(0, _entretien.RetirerLibresObsoletes(vide));
        Assert.Equal(0, _entretien.RetirerLibresObsoletes(casse));
        Assert.Equal(avant, Compter("pack"));
    }
}
