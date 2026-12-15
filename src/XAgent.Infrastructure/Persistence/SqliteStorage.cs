using Microsoft.Data.Sqlite;

namespace XAgent.Infrastructure.Persistence;

public static class SqliteStorage
{
    private const string RepositoryMarker = "XAgent.slnx";

    // Relative paths resolve from the repository root, so Worker, Api and dotnet-ef share one file
    // whichever folder they start in. Outside the repository they resolve from the current folder.
    // SQLite creates the database file but not its folder, so the folder is created here.
    public static string Prepare(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (builder.Mode == SqliteOpenMode.Memory
            || string.IsNullOrWhiteSpace(builder.DataSource)
            || builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return connectionString;
        }

        if (!Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(BaseFolder(), builder.DataSource));
        }

        var folder = Path.GetDirectoryName(builder.DataSource);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        return builder.ToString();
    }

    private static string BaseFolder() =>
        FindRepositoryRoot(AppContext.BaseDirectory)
        ?? FindRepositoryRoot(Directory.GetCurrentDirectory())
        ?? Directory.GetCurrentDirectory();

    private static string? FindRepositoryRoot(string start)
    {
        for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, RepositoryMarker)))
            {
                return folder.FullName;
            }
        }

        return null;
    }
}
