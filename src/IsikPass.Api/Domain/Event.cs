namespace IsikPass.Api.Domain;

public sealed class Event
{
    public int Id { get; set; }
    public int ClubId { get; set; }
    public Club Club { get; set; } = null!;
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public required string Location { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime RegistrationDeadline { get; set; }
    public decimal Price { get; set; }
    public int Capacity { get; set; }
    public int ReservedSeats { get; set; } // changed only by the atomic updates in Data/Queries
    public int PaymentWindowHours { get; set; } = 24;
    public string PaymentInstructions { get; set; } = "";
    public EventStatus Status { get; set; }
    public string? ImageFile { get; set; } // stored photo name, see EventImageStore

    public bool IsFree => Price == 0;
    public int RemainingSeats => Math.Max(0, Capacity - ReservedSeats);

    // Open = published, deadline not passed, not started.
    public bool IsRegistrationOpen(DateTime now) =>
        Status == EventStatus.Published && now < RegistrationDeadline && now < StartsAt;

    // Payment is due within the window, but never after the event starts (BR3).
    public DateTime PaymentDeadlineFor(DateTime registeredAt)
    {
        var deadline = registeredAt.AddHours(PaymentWindowHours);
        return deadline < StartsAt ? deadline : StartsAt;
    }

    public void Publish()
    {
        DomainException.ThrowIfNot(Status == EventStatus.Draft, "Not possible", "Only a draft event can be published.");
        Status = EventStatus.Published;
    }

    public void Cancel()
    {
        DomainException.ThrowIfNot(Status != EventStatus.Cancelled, "Not possible", "This event is already cancelled.");
        Status = EventStatus.Cancelled;
    }
}
