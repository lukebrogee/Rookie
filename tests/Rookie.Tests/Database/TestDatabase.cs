using Npgsql;

namespace Rookie.Tests.Database;

/// <summary>Opens the throwaway test database with Rookie's tables in it.</summary>
internal static class TestDatabase
{
    private static readonly SemaphoreSlim Creating = new(1, 1);

    public static async Task<NpgsqlDataSource> OpenAsync()
    {
        var database = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable)!);
        var schema = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", "schema.sql"));

        await Creating.WaitAsync();
        try
        {
            await using var command = database.CreateCommand(schema);
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            Creating.Release();
        }

        return database;
    }
}
