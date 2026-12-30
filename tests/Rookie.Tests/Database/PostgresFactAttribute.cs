namespace Rookie.Tests.Database;

/// <summary>
/// Runs only when ROOKIE_TEST_DATABASE names a throwaway PostgreSQL 18 database (see docs/database.md).
/// Never point it at real chats.
/// </summary>
internal sealed class PostgresFactAttribute : FactAttribute
{
    public const string Variable = "ROOKIE_TEST_DATABASE";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"{Variable} is not set";
        }
    }
}
