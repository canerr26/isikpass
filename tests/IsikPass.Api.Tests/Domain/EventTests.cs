using IsikPass.Api.Domain;

namespace IsikPass.Api.Tests.Domain;

public class EventTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    internal static Event NewEvent(decimal price = 100, int capacity = 10, EventStatus status = EventStatus.Published,
        double startsInHours = 72, double deadlineInHours = 48) => new()
    {
        Id = 1,
        Title = "Test",
        Location = "Hall",
        Price = price,
        Capacity = capacity,
        Status = status,
        StartsAt = Now.AddHours(startsInHours),
        RegistrationDeadline = Now.AddHours(deadlineInHours)
    };

    [Fact]
    public void Registration_is_open_for_published_event_before_deadline() =>
        Assert.True(NewEvent().IsRegistrationOpen(Now));

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Cancelled)]
    public void Registration_is_closed_unless_published(EventStatus status) =>
        Assert.False(NewEvent(status: status).IsRegistrationOpen(Now));

    [Fact]
    public void Registration_closes_at_deadline() =>
        Assert.False(NewEvent(deadlineInHours: 0).IsRegistrationOpen(Now));

    [Fact]
    public void Payment_deadline_is_end_of_payment_window() =>
        Assert.Equal(Now.AddHours(24), NewEvent().PaymentDeadlineFor(Now));

    [Fact]
    public void Payment_deadline_never_passes_event_start() =>
        Assert.Equal(Now.AddHours(5), NewEvent(startsInHours: 5, deadlineInHours: 4).PaymentDeadlineFor(Now));

    [Fact]
    public void Remaining_seats_never_go_negative()
    {
        var ev = NewEvent(capacity: 2);
        ev.ReservedSeats = 3;
        Assert.Equal(0, ev.RemainingSeats);
    }

    [Fact]
    public void Only_draft_can_be_published()
    {
        var ev = NewEvent(status: EventStatus.Draft);
        ev.Publish();
        Assert.Equal(EventStatus.Published, ev.Status);
        Assert.Throws<DomainException>(ev.Publish);
    }

    [Fact]
    public void Cancelled_event_cannot_be_cancelled_again()
    {
        var ev = NewEvent();
        ev.Cancel();
        Assert.Throws<DomainException>(ev.Cancel);
    }
}
