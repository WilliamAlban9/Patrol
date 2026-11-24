using DbUp;

namespace Patrol.Data;

/// <summary>Creates the database if needed and applies the numbered scripts embedded in this assembly.</summary>
public static class DatabaseMigrator
{
    public static void Upgrade(string connectionString)
    {
        EnsureDatabase.For.SqlDatabase(connectionString);

        var upgrader = DeployChanges.To
            .SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(typeof(DatabaseMigrator).Assembly)
            .WithTransactionPerScript()
            .LogToConsole()
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            throw new InvalidOperationException("Database upgrade failed.", result.Error);
        }
    }
}
