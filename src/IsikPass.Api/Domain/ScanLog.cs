namespace IsikPass.Api.Domain;

// One row per gate scan, kept for auditing.
public sealed class ScanLog
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public int? TicketId { get; set; }
    public int ScannedById { get; set; }
    public DateTime ScannedAt { get; set; }
    public ScanResult Result { get; set; }
    public string RawInput { get; set; } = "";
}
