using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Reviews;

// Ratings and comments. Only students who held a confirmed seat may review, and only once the event has started.
public sealed class ReviewService(AppDb db, Clock clock)
{
    public const int ShownReviews = 50;

    public async Task<EventReviews> GetAsync(int userId, int clubId, int eventId, CancellationToken ct)
    {
        await EnsureVisibleAsync(eventId, clubId, ct);
        var reviews = db.Reviews.AsNoTracking().Where(r => r.EventId == eventId);

        var count = await reviews.CountAsync(ct);
        var average = count == 0 ? (double?)null : Math.Round(await reviews.AverageAsync(r => r.Rating, ct), 1);
        var rows = await reviews
            .OrderByDescending(r => r.UserId == userId).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(ShownReviews)
            .Select(r => new { r.Id, r.Rating, r.Comment, r.User.FullName, r.CreatedAt, r.UpdatedAt, r.UserId })
            .ToListAsync(ct);
        var items = rows.Select(r => new ReviewItem(r.Id, r.Rating, r.Comment, Review.ShortName(r.FullName),
            r.CreatedAt, r.UpdatedAt, r.UserId == userId)).ToList();

        return new EventReviews(average, count, await MayReviewAsync(userId, eventId, ct), items.FirstOrDefault(i => i.IsMine), items);
    }

    // Creates the student's review or replaces it.
    public async Task SaveMineAsync(int userId, int eventId, ReviewInput input, CancellationToken ct)
    {
        var comment = input.Comment?.Trim() ?? "";
        new FieldErrors()
            .Check(input.Rating is >= 1 and <= 5, "rating", "Choose 1 to 5 stars.")
            .Check(comment.Length <= Review.MaxCommentLength, "comment", $"The comment is too long (max. {Review.MaxCommentLength} characters).")
            .ThrowIfAny();
        await EnsureVisibleAsync(eventId, clubId: -1, ct);
        DomainException.ThrowIfNot(await MayReviewAsync(userId, eventId, ct), "Not possible",
            "Only students who took part can review this event, once it has started.");

        var now = clock.Now;
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId, ct);
        if (review is null)
        {
            review = new Review { EventId = eventId, UserId = userId, CreatedAt = now };
            db.Reviews.Add(review);
        }
        else
        {
            review.UpdatedAt = now;
        }
        review.Rating = input.Rating;
        review.Comment = comment;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw new DomainException("Changed meanwhile", "Your review was saved in another window. Reload and try again.");
        }
    }

    public async Task DeleteMineAsync(int userId, int eventId, CancellationToken ct)
    {
        var deleted = await db.Reviews.Where(r => r.EventId == eventId && r.UserId == userId).ExecuteDeleteAsync(ct);
        if (deleted == 0) throw new NotFoundException("You have not reviewed this event.");
    }

    public Task<List<AdminReviewItem>> RecentAsync(CancellationToken ct) =>
        db.Reviews.AsNoTracking()
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(100)
            .Select(r => new AdminReviewItem(r.Id, r.EventId, r.Event.Title, r.Event.Club.Name, r.User.FullName, r.User.Email,
                r.Rating, r.Comment, r.CreatedAt))
            .ToListAsync(ct);

    // Moderation: an administrator removes any review.
    public async Task DeleteAsync(int reviewId, CancellationToken ct)
    {
        var deleted = await db.Reviews.Where(r => r.Id == reviewId).ExecuteDeleteAsync(ct);
        if (deleted == 0) throw new NotFoundException("Review not found.");
    }

    // A confirmed registration for an event that has started (cancelled events cancel their registrations).
    private Task<bool> MayReviewAsync(int userId, int eventId, CancellationToken ct)
    {
        var now = clock.Now;
        return db.Registrations.AnyAsync(r => r.EventId == eventId && r.UserId == userId
            && r.Status == RegistrationStatus.Confirmed && r.Event.StartsAt <= now, ct);
    }

    // Same visibility as the event page: drafts only for their own club.
    private async Task EnsureVisibleAsync(int eventId, int clubId, CancellationToken ct)
    {
        var visible = await db.Events.AnyAsync(e => e.Id == eventId && (e.Status != EventStatus.Draft || e.ClubId == clubId), ct);
        if (!visible) throw new NotFoundException("This event does not exist.");
    }
}
