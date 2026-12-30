namespace PersonalProductivityIsland.Models;

public sealed class NoteItem
{
    public long Id { get; init; }
    public string Content { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}
