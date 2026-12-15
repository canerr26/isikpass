public static class PaymentStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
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
    public string Code { get; set; } = "";
    public DateTime IssuedAt { get; set; } = DateTime.Now;
    public DateTime? UsedAt { get; set; }
}

public record EventInput(string Name, string? Description, string? Location, DateTime StartsAt, int Capacity, decimal Price);
public record RegisterRequest(string StudentName, string StudentEmail, string? PaymentReference);
public record RejectRequest(string? Reason);
public record ValidateRequest(string Code, int? EventId);
public record ValidateResult(string Status, string Message, string? StudentName, string? EventName, DateTime? UsedAt);

public static class EventRules
{
    public static string? Check(EventInput input, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return "Etkinlik adi boş olamaz.";
        if (input.Capacity <= 0) return "Kapasite 0'dan büyük olmali.";
        if (input.Price < 0) return "Ucret negatif olamaz.";
        if (isNew && input.StartsAt <= DateTime.Now) return "Tarih gelecekte olmalı.";
        return null;
    }
}