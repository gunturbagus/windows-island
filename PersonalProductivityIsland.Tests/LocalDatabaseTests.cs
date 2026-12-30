using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using PersonalProductivityIsland.Models;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

[Collection("Database")] // Shares one file with the timer tests, so they take turns.
public class LocalDatabaseTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));

    /// <summary>Runs before anything else, so no test can touch the real notes and tasks.</summary>
    [ModuleInitializer]
    internal static void UseTemporaryFolder() => Environment.SetEnvironmentVariable("ISLAND_DATA_DIR", Folder);

    [Fact]
    public void Upgrades_an_older_database_and_keeps_its_tasks()
    {
        Assert.StartsWith(Folder, LocalDatabase.DatabaseLocation);
        Directory.CreateDirectory(Folder);
        SqliteConnection.ClearAllPools();
        File.Delete(LocalDatabase.DatabaseLocation); // The timer tests may have run first.
        using (var connection = new SqliteConnection($"Data Source={LocalDatabase.DatabaseLocation}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE Tasks (Id INTEGER PRIMARY KEY AUTOINCREMENT, Title TEXT NOT NULL, Deadline TEXT NOT NULL,
                    IsDone INTEGER NOT NULL DEFAULT 0, CreatedAt TEXT NOT NULL);
                INSERT INTO Tasks (Title, Deadline, CreatedAt) VALUES ('Lama', '2027-01-05T10:00:00', '2026-12-01T10:00:00');
                """;
            command.ExecuteNonQuery();
        }

        LocalDatabase.Initialize();
        LocalDatabase.Initialize(); // Every start runs this.

        var old = Assert.Single(LocalDatabase.GetTasks());
        Assert.Equal("Lama", old.Title);
        Assert.True(old.Repeat.IsNever);

        var deadline = new DateTime(2027, 1, 12, 9, 0, 0);
        LocalDatabase.AddTask("Bayar listrik", deadline, Repeat.Monthly(12));
        var added = LocalDatabase.GetTasks().Single(t => t.Title == "Bayar listrik");
        Assert.Equal(Repeat.Monthly(12), added.Repeat);

        LocalDatabase.SnoozeTask(added.Id, deadline.AddMinutes(10));
        Assert.Equal(deadline.AddMinutes(10), LocalDatabase.GetTasks().Single(t => t.Id == added.Id).RemindAt);

        LocalDatabase.UpdateTask(added.Id, added.Title, deadline.AddMonths(1), false, added.Repeat);
        Assert.Equal(deadline.AddMonths(1), LocalDatabase.GetTasks().Single(t => t.Id == added.Id).RemindAt);
    }
}
