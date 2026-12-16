namespace IsikPass.Api.Domain;

public sealed class User
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; } // always lower-case
    public string? StudentNumber { get; set; }
    public string? Department { get; set; }
    public string PasswordHash { get; set; } = "";
    public Role Role { get; set; }
    public int? ClubId { get; set; } // the club an event manager runs
    public Club? Club { get; set; }
    public DateTime CreatedAt { get; set; }
}
