using System.Text.Json.Serialization;

namespace IsikPass.Api.Domain;

public enum Role { Student, EventManager, Administrator }

public enum EventStatus { Draft, Published, Cancelled }

public enum RegistrationStatus { PendingPayment, PaymentSubmitted, Confirmed, Cancelled, Expired }

public enum PaymentMethod { BankTransfer, Cash }

public enum PaymentStatus { Submitted, Approved, Rejected }

public enum TicketStatus { Active, Used, Void }

// Gate results keep the upper-case names of the API contract.
public enum ScanResult
{
    [JsonStringEnumMemberName("VALID")] Valid,
    [JsonStringEnumMemberName("ALREADY_USED")] AlreadyUsed,
    [JsonStringEnumMemberName("INVALID")] Invalid
}
