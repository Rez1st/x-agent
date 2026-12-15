using Microsoft.Data.Sqlite;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Tests.Persistence;

public class SqliteStorageTests
{
    [Fact]
    public void Relative_path_resolves_from_repository_root()
    {
        var prepared = SqliteStorage.Prepare("Data Source=data/local/xagent.db");

        var expected = Path.Combine(RepositoryRoot(), "data", "local", "xagent.db");
        Assert.Equal(Path.GetFullPath(expected), DataSource(prepared));
    }

    [Theory]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=shared;Mode=Memory;Cache=Shared")]
    public void In_memory_database_is_left_as_is(string connectionString)
    {
        Assert.Equal(connectionString, SqliteStorage.Prepare(connectionString));
    }

    [Fact]
    public void Absolute_path_gets_its_folder_created()
    {
        var root = Path.Combine(Path.GetTempPath(), "xagent-tests-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(root, "a", "b", "test.db");
        try
        {
            var prepared = SqliteStorage.Prepare($"Data Source={file}");

            Assert.Equal(file, DataSource(prepared));
            Assert.True(Directory.Exists(Path.GetDirectoryName(file)));
            Assert.False(File.Exists(file));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static string DataSource(string connectionString) =>
        new SqliteConnectionStringBuilder(connectionString).DataSource;

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "XAgent.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("XAgent.slnx not found above the test output folder.");
    }
}
