using System.Text.Json;
using Dapper;
using Revisions.Core.Collections;

namespace Revisions.Data;

/// <summary>
/// Remises en ordre des collections, au démarrage et sans toucher à la progression des cours livrés :
/// noms affichés à jour, parcours d'anglais A1 → C1 séparé de l'anglais du BTS, anciennes séances libres retirées.
/// Chaque étape peut être rejouée sans effet quand tout est déjà en ordre.
/// </summary>
public sealed class EntretienCollections(BaseDeDonnees baseDeDonnees)
{
    /// <summary>Lance les trois étapes. <paramref name="dossierCoursLibres"/> : « contenu-libre/packs » livré avec Atome (ou null).</summary>
    /// <returns>Nombre de packs libres obsolètes retirés.</returns>
    public int Appliquer(string? dossierCoursLibres)
    {
        RenommerCollections();
        SeparerAnglais();
        return RetirerLibresObsoletes(dossierCoursLibres);
    }

    /// <summary>Les clés en base ne changent pas : seul le nom affiché des trois collections est remis à jour.</summary>
    public void RenommerCollections()
    {
        using var connexion = baseDeDonnees.Ouvrir();
        foreach (string cle in new[] { Collections.Libres, Collections.Anglais, Collections.MesPacks })
            connexion.Execute("UPDATE collection SET nom = @nom WHERE cle = @cle AND nom <> @nom",
                new { cle, nom = Collections.NomParDefaut(cle) });
    }

    /// <summary>
    /// Range les packs « en-… » dans leur matière « Anglais général », à part de l'« Anglais » du BTS,
    /// et remet cette dernière dans son bloc (le dernier import d'un pack en-… avait pu lui donner le bloc « Langue »).
    /// </summary>
    public void SeparerAnglais()
    {
        using var connexion = baseDeDonnees.Ouvrir();
        if (connexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pack WHERE id LIKE 'en-%'") == 0) return;
        using var transaction = connexion.BeginTransaction();
        connexion.Execute(
            """
            INSERT INTO matiere (nom, bloc) VALUES (@nom, @bloc)
            ON CONFLICT(nom) DO UPDATE SET bloc = excluded.bloc
            """, new { nom = Collections.MatiereAnglais, bloc = Collections.BlocAnglais }, transaction);
        connexion.Execute(
            "UPDATE pack SET matiere_id = (SELECT id FROM matiere WHERE nom = @nom) WHERE id LIKE 'en-%'",
            new { nom = Collections.MatiereAnglais }, transaction);
        // L'« Anglais » du BTS reprend le bloc de ses propres séances (ex. « Bloc 5 »).
        connexion.Execute("UPDATE matiere SET bloc = 'Bloc 5' WHERE nom = 'Anglais' AND bloc = @langue",
            new { langue = Collections.BlocAnglais }, transaction);
        transaction.Commit();
    }

    /// <summary>
    /// Retire de la base les packs de la collection « libres » dont l'id n'est plus livré avec Atome
    /// (anciens brouillons), avec leurs sections, cartes, états et historique.
    /// Garde-fou : rien n'est retiré si le dossier livré est introuvable, vide ou contient un fichier illisible.
    /// </summary>
    /// <returns>Nombre de packs retirés.</returns>
    public int RetirerLibresObsoletes(string? dossierCoursLibres)
    {
        var livres = IdsLivres(dossierCoursLibres);
        if (livres is null || livres.Count == 0) return 0;

        using var connexion = baseDeDonnees.Ouvrir();
        var obsoletes = connexion.Query<string>("SELECT id FROM pack WHERE collection = @cle", new { cle = Collections.Libres })
            .Where(id => !livres.Contains(id)).ToList();
        if (obsoletes.Count == 0) return 0;

        using var transaction = connexion.BeginTransaction();
        foreach (string id in obsoletes)
        {
            var p = new { id };
            const string cartes = "SELECT id FROM carte WHERE pack_id = @id";
            connexion.Execute($"DELETE FROM revision WHERE carte_id IN ({cartes})", p, transaction);
            connexion.Execute($"DELETE FROM etat_carte WHERE carte_id IN ({cartes})", p, transaction);
            connexion.Execute("DELETE FROM carte WHERE pack_id = @id", p, transaction);
            connexion.Execute("DELETE FROM section WHERE pack_id = @id", p, transaction);
            connexion.Execute("DELETE FROM parcours_lecture WHERE pack_id = @id", p, transaction);
            connexion.Execute("DELETE FROM signalement WHERE pack_id = @id", p, transaction);
            connexion.Execute("DELETE FROM acquis WHERE chemin = '§' || @id OR chemin LIKE '%' || char(31) || '§' || @id", p, transaction);
            connexion.Execute("DELETE FROM pack WHERE id = @id", p, transaction);
        }
        transaction.Commit();
        return obsoletes.Count;
    }

    /// <summary>Ids des packs livrés dans le dossier, ou null si on ne peut pas les connaître avec certitude.</summary>
    private static HashSet<string>? IdsLivres(string? dossier)
    {
        if (dossier is null || !Directory.Exists(dossier)) return null;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (string fichier in Directory.EnumerateFiles(dossier, "*.json", SearchOption.AllDirectories))
            {
                if (Revisions.Core.Positionnement.LecteurBanque.EstFichierDeTest(fichier)) continue;
                using var doc = JsonDocument.Parse(File.ReadAllBytes(fichier));
                if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("id", out var id)
                    || id.ValueKind != JsonValueKind.String) return null;
                ids.Add(id.GetString()!);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;   // dossier à moitié lisible : on ne retire rien
        }
        return ids;
    }
}
