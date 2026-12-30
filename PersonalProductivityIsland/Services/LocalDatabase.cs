using System.IO;
using Microsoft.Data.Sqlite;
using PersonalProductivityIsland.Models;

namespace PersonalProductivityIsland.Services;

public static class LocalDatabase
{
    // ISLAND_DATA_DIR lets tests run without touching the real notes and tasks.
    private static readonly string DataDirectory = Environment.GetEnvironmentVariable("ISLAND_DATA_DIR") ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PersonalProductivityIsland");

    private static readonly string DatabasePath = Path.Combine(DataDirectory, "island.db");
    private static string ConnectionString => $"Data Source={DatabasePath}";

    public static string DatabaseLocation => DatabasePath;

    public static void Initialize()
    {
        Directory.CreateDirectory(DataDirectory);
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Notes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Content TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Tasks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Title TEXT NOT NULL,
                Deadline TEXT NOT NULL,
                IsDone INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Settings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();

        // Added in 3.5. Older versions name their columns, so they can still use the same file.
        AddColumn(connection, "Repeat", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, "SnoozedUntil", "TEXT NULL");
    }

    private static void AddColumn(SqliteConnection connection, string name, string type)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Tasks') WHERE name = $name;";
        command.Parameters.AddWithValue("$name", name);
        if (Convert.ToInt64(command.ExecuteScalar()) > 0)
            return;
        command.CommandText = $"ALTER TABLE Tasks ADD COLUMN {name} {type};";
        command.ExecuteNonQuery();
    }

    public static void SaveSetting(string key, string value)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Settings (Key, Value) VALUES ($key, $value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    public static string? LoadSetting(string key)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Settings WHERE Key = $key LIMIT 1;";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string;
    }

    public static void SaveDraft(string content)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Settings (Key, Value) VALUES ('note_draft', $value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        command.Parameters.AddWithValue("$value", content);
        command.ExecuteNonQuery();
    }

    public static string LoadDraft()
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Settings WHERE Key = 'note_draft' LIMIT 1;";
        return command.ExecuteScalar() as string ?? string.Empty;
    }

    public static void AddNote(string content)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Notes (Content, CreatedAt) VALUES ($content, $created);";
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$created", DateTime.Now.ToString("O"));
        command.ExecuteNonQuery();
    }

    public static List<NoteItem> GetNotes()
    {
        var items = new List<NoteItem>();
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Content, CreatedAt FROM Notes ORDER BY Id DESC;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new NoteItem
            {
                Id = reader.GetInt64(0),
                Content = reader.GetString(1),
                CreatedAt = DateTime.TryParse(reader.GetString(2), out var created) ? created : DateTime.Now
            });
        }
        return items;
    }

    public static void DeleteNote(long id)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Notes WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public static void AddTask(string title, DateTime deadline, Repeat repeat = default)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Tasks (Title, Deadline, IsDone, CreatedAt, Repeat) VALUES ($title, $deadline, 0, $created, $repeat);";
        command.Parameters.AddWithValue("$repeat", repeat.Code);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$deadline", deadline.ToString("O"));
        command.Parameters.AddWithValue("$created", DateTime.Now.ToString("O"));
        command.ExecuteNonQuery();
    }

    public static List<TaskItem> GetTasks()
    {
        var items = new List<TaskItem>();
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Title, Deadline, IsDone, Repeat, SnoozedUntil FROM Tasks ORDER BY IsDone ASC, Deadline ASC;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new TaskItem
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                Deadline = DateTime.TryParse(reader.GetString(2), out var deadline) ? deadline : DateTime.Now,
                IsDone = reader.GetInt64(3) == 1,
                Repeat = new Repeat(reader.GetInt32(4)),
                SnoozedUntil = !reader.IsDBNull(5) && DateTime.TryParse(reader.GetString(5), out var snoozed) ? snoozed : null
            });
        }
        return items;
    }

    /// <summary>Saves an edited task. Also ends a postponed reminder.</summary>
    public static void UpdateTask(long id, string title, DateTime deadline, bool isDone, Repeat repeat)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tasks SET Title = $title, Deadline = $deadline, IsDone = $done, Repeat = $repeat, SnoozedUntil = NULL WHERE Id = $id;";
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$deadline", deadline.ToString("O"));
        command.Parameters.AddWithValue("$done", isDone ? 1 : 0);
        command.Parameters.AddWithValue("$repeat", repeat.Code);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public static void SnoozeTask(long id, DateTime until)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tasks SET SnoozedUntil = $until WHERE Id = $id;";
        command.Parameters.AddWithValue("$until", until.ToString("O"));
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public static void SetTaskDone(long id, bool isDone)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tasks SET IsDone = $done WHERE Id = $id;";
        command.Parameters.AddWithValue("$done", isDone ? 1 : 0);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public static void DeleteTask(long id)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Tasks WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }
}
