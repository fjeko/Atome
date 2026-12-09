using Dapper;
using Microsoft.Data.Sqlite;
using Revisions.Core.Options;

namespace Revisions.Data;

/// <summary>
/// Applique l'option du BTS SIO (SLAM / SISR) : le Bloc 2 de l'autre option est masqué, pack par pack.
/// Comme pour les collections, masquer ne supprime rien : le pack reçoit masque_option = 1 et ses cartes et sections
/// passent à archivee = 3 (absentes de la bibliothèque, des sessions, des statistiques et des TD). Changer d'option remet tout en place.
/// La règle de détection est dans <see cref="OptionBts"/> (Core, testée).
/// </summary>
public sealed class DepotOption(BaseDeDonnees baseDeDonnees)
{
    /// <summary>Recalcule le masquage de tous les packs d'après l'option enregistrée (à appeler après un changement d'option).</summary>
    public void Appliquer()
    {
        using var connexion = baseDeDonnees.Ouvrir();
        using var transaction = connexion.BeginTransaction();
        string? option = LireOption(connexion, transaction);
        var packs = connexion.Query<string>("SELECT p.id FROM pack p", transaction: transaction).ToList();
        foreach (string id in packs) AppliquerAuPack(connexion, transaction, id, option);
        transaction.Commit();
    }

    /// <summary>
    /// Applique l'option à un seul pack, dans la transaction de l'appelant. L'import l'appelle après chaque pack :
    /// une réimportation remet les cartes à archivee = 0, il faut donc les remasquer.
    /// </summary>
    internal static void AppliquerAuPack(SqliteConnection connexion, SqliteTransaction transaction, string packId, string? option = null)
    {
        option ??= LireOption(connexion, transaction);
        var pack = connexion.QueryFirstOrDefault<(string Matiere, long MasqueActuel, long CollectionMasquee)>(
            """
            SELECT m.nom, p.masque_option, COALESCE(col.masque, 0)
            FROM pack p JOIN matiere m ON m.id = p.matiere_id
            LEFT JOIN collection col ON col.cle = p.collection
            WHERE p.id = @packId
            """, new { packId }, transaction);
        if (pack.Matiere is null) return;

        if (OptionBts.EstMasque(option, packId, pack.Matiere))
        {
            // Masquer (aussi si des cartes viennent d'être remises à 0 ou 2 par un import).
            connexion.Execute("UPDATE carte SET archivee = 3 WHERE archivee IN (0, 2) AND pack_id = @packId", new { packId }, transaction);
            connexion.Execute("UPDATE section SET archivee = 3 WHERE archivee IN (0, 2) AND pack_id = @packId", new { packId }, transaction);
            if (pack.MasqueActuel == 0) connexion.Execute("UPDATE pack SET masque_option = 1 WHERE id = @packId", new { packId }, transaction);
        }
        else if (pack.MasqueActuel != 0)
        {
            // Restaurer : visible, ou resté à l'écart si sa collection est masquée entre-temps.
            int retour = pack.CollectionMasquee != 0 ? 2 : 0;
            connexion.Execute("UPDATE carte SET archivee = @retour WHERE archivee = 3 AND pack_id = @packId", new { packId, retour }, transaction);
            connexion.Execute("UPDATE section SET archivee = @retour WHERE archivee = 3 AND pack_id = @packId", new { packId, retour }, transaction);
            connexion.Execute("UPDATE pack SET masque_option = 0 WHERE id = @packId", new { packId }, transaction);
        }
    }

    private static string? LireOption(SqliteConnection connexion, SqliteTransaction transaction) =>
        OptionBts.Normaliser(connexion.ExecuteScalar<string?>("SELECT valeur FROM reglage WHERE cle = 'option_bts'", transaction: transaction));
}
