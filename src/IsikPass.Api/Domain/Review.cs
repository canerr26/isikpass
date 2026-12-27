namespace IsikPass.Api.Domain;

// A participant's rating (1–5) and optional comment, one per student and event.
public sealed class Review
{
    public const int MaxCommentLength = 1000;

    public int Id { get; set; }
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // "Ayşe Demir" -> "Ayşe D.", so other students see who wrote it without the full name.
    public static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? fullName : $"{parts[0]} {parts[^1][0]}.";
    }
}
