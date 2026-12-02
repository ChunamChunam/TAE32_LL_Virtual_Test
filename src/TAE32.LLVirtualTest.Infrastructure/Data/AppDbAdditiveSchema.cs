using Microsoft.EntityFrameworkCore;

namespace TAE32.LLVirtualTest.Infrastructure.Data;

/// <summary>
/// Idempotent additive SQLite columns that are not yet covered by EF migrations.
/// Matches the startup ALTER sequence used by the WPF app.
/// </summary>
public static class AppDbAdditiveSchema
{
    public static async Task EnsureAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        foreach (var sql in new[]
                 {
                     """ALTER TABLE "LlTestRuns" ADD COLUMN "StaticAnalysisJson" TEXT""",
                     """ALTER TABLE "LlFunctions" ADD COLUMN "StaticAnalysisJson" TEXT""",
                     """ALTER TABLE "LlFunctions" ADD COLUMN "StaticAnalysisStamp" TEXT"""
                 })
        {
            try { await db.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false); }
            catch { /* column already exists */ }
        }
    }
}
