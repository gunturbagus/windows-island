namespace PersonalProductivityIsland.Models;

public sealed class TaskItem
{
    public long Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateTime Deadline { get; init; }
    public bool IsDone { get; init; }
    public Repeat Repeat { get; init; }

    /// <summary>Set when the reminder was postponed. The deadline itself stays the same.</summary>
    public DateTime? SnoozedUntil { get; init; }

    public DateTime RemindAt => SnoozedUntil ?? Deadline;
}
