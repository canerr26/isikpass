namespace IsikPass.Api.Domain;

public sealed class Club
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = "";
}
