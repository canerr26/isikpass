using System.Text.Json.Serialization;

public static class PaymentStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public static class TicketStatus
{
    public const string Active = "Active";
    public const string Used = "Used";
    public const string Void = "Void";
}

public static class ValidateResults
{
    public const string Valid = "VALID";
    public const string AlreadyUsed = "ALREADY_USED";
    public const string Invalid = "INVALID";
}

public class EventItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Location { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public int Capacity { get; set; }
    public decimal Price { get; set; }
}

public class Registration
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public string StudentName { get; set; } = "";
    public string StudentEmail { get; set; } = "";
    public string StudentNumber { get; set; } = "";
    public string PaymentReference { get; set; } = "";
    public string Status { get; set; } = PaymentStatus.Pending;
    public string? RejectReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Ticket
{
    public int Id { get; set; }
    public int RegistrationId { get; set; }
    public int EventId { get; set; }
    public string Token { get; set; } = "";   // the 256-bit secret inside the QR
    public string Code { get; set; } = "";    // short code typed by hand, e.g. IP-7F3A-91C2
    public string Status { get; set; } = TicketStatus.Active;
    public DateTime IssuedAt { get; set; } = DateTime.Now;
    public DateTime? UsedAt { get; set; }
}

public record EventInput(string Name, string? Description, string? Location, DateTime StartsAt, int Capacity, decimal Price);
public record RegisterRequest(string StudentName, string StudentEmail, string? StudentNumber, string? PaymentReference);
public record RejectRequest(string? Reason);
public record ValidateRequest(string? TokenOrCode);

// Response from the contract: { result, name?, studentNumber?, firstUsedAt? }. Empty fields are not written to the JSON.
public record ValidateResult(
    string Result,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StudentNumber = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? FirstUsedAt = null);

public static class EventRules
{
    public static string? Check(EventInput input, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return "Event name cannot be empty.";
        if (input.Capacity <= 0) return "Capacity must be greater than 0.";
        if (input.Price < 0) return "Price cannot be negative.";
        if (isNew && input.StartsAt <= DateTime.Now) return "The date must be in the future.";
        return null;
    }
}