using Microsoft.Data.Sqlite;

namespace TAE32.LLVirtualTest.Infrastructure.Data;

internal static class SqliteDatabaseFileHelper
{
    /// <summary>Flush WAL into the main file so File.Copy backups / post-restore reads see full data.</summary>
    public static void CheckpointMainFile(string databasePath)
    {
        if (!File.Exists(databasePath))
            return;

        SqliteConnection.ClearAllPools();
        DeleteSidecarFiles(databasePath);

        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 60
        }.ToString();

        using var conn = new SqliteConnection(cs);
        conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA busy_timeout=60000;";
            cmd.ExecuteNonQuery();
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            cmd.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();
    }

    public static void DeleteSidecarFiles(string databasePath)
    {
        foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
        {
            var path = databasePath + suffix;
            if (!File.Exists(path)) continue;
            try { File.Delete(path); }
            catch { /* ignore locked sidecars */ }
        }
    }
}