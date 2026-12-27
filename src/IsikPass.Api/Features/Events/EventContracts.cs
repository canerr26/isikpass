using IsikPass.Api.Domain;
using IsikPass.Api.Web;

namespace IsikPass.Api.Features.Events;

public sealed record EventFilter(
    string? Q, int? ClubId, decimal? MinPrice, decimal? MaxPrice, DateOnly? From, DateOnly? To, int? Page);

public sealed record Paged<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public record EventSummary(
    int EventId, string Title, int ClubId, string ClubName, DateTime StartDateTime, string Location,
    decimal Price, int RemainingSeats, bool RegistrationOpen, EventStatus Status, string? ImageUrl)
{
    // Needs Club loaded.
    public static EventSummary From(Event e, DateTime now) => new(
        e.Id, e.Title, e.ClubId, e.Club.Name, e.StartsAt, e.Location,
        e.Price, e.RemainingSeats, e.IsRegistrationOpen(now), e.Status, ImageUrlOf(e.Id, e.ImageFile));

    // A new photo gets a new file name, so the URL changes with it and browsers may cache each one for good.
    public static string? ImageUrlOf(int eventId, string? imageFile) =>
        imageFile is null ? null : $"/api/events/{eventId}/image?v={Path.GetFileNameWithoutExtension(imageFile)}";
}

public sealed record MyRegistration(int RegistrationId, RegistrationStatus Status);

// The list item plus the fields of the detail page.
public sealed record EventDetail : EventSummary
{
    public EventDetail(Event e, DateTime now, MyRegistration? mine) : base(From(e, now))
    {
        Description = e.Description;
        Capacity = e.Capacity;
        RegistrationDeadline = e.RegistrationDeadline;
        PaymentWindowHours = e.PaymentWindowHours;
        MyRegistration = mine;
    }

    public string Description { get; }
    public int Capacity { get; }
    public DateTime RegistrationDeadline { get; }
    public int PaymentWindowHours { get; }
    public MyRegistration? MyRegistration { get; }
}

public sealed record EventCreated(int EventId);

// Body of create and update calls from a club's event manager.
public sealed record EventInput(
    string? Title, string? Description, string? Location, DateTime StartDateTime, DateTime RegistrationDeadline,
    decimal Price, int Capacity, int PaymentWindowHours, string? PaymentInstructions)
{
    private DateTime StartsAt => Clock.AsUtc(StartDateTime);
    private DateTime Deadline => Clock.AsUtc(RegistrationDeadline);

    // When editing, dates left unchanged may already be in the past, so typos can still be fixed late.
    public void Validate(DateTime now, Event? existing = null) => new FieldErrors()
        .Check(Title?.Trim().Length is > 0 and <= 200, "title", "Title is required (max. 200 characters).")
        .Check(Location?.Trim().Length is > 0 and <= 200, "location", "Location is required (max. 200 characters).")
        .Check((Description?.Length ?? 0) <= 4000, "description", "Description is too long (max. 4000 characters).")
        .Check(StartsAt > now || StartsAt == existing?.StartsAt, "startDateTime", "The event must start in the future.")
        .Check((Deadline > now || Deadline == existing?.RegistrationDeadline) && Deadline <= StartsAt,
            "registrationDeadline", "The deadline must be in the future and not after the start.")
        .Check(Price is >= 0 and <= 100_000, "price", "Price must be between 0 and 100000.")
        .Check(Capacity is > 0 and <= 100_000, "capacity", "Capacity must be between 1 and 100000.")
        .Check(PaymentWindowHours is >= 1 and <= 168, "paymentWindowHours", "Payment window must be 1 to 168 hours.")
        .Check(Price == 0 || !string.IsNullOrWhiteSpace(PaymentInstructions), "paymentInstructions",
            "Paid events need payment instructions.")
        .ThrowIfAny();

    public void ApplyTo(Event e)
    {
        e.Title = Title!.Trim();
        e.Description = Description?.Trim() ?? "";
        e.Location = Location!.Trim();
        e.StartsAt = StartsAt;
        e.RegistrationDeadline = Deadline;
        e.Price = Price;
        e.Capacity = Capacity;
        e.PaymentWindowHours = PaymentWindowHours;
        e.PaymentInstructions = PaymentInstructions?.Trim() ?? "";
    }
}
