namespace IsikPass.Api.Features.Reviews;

public sealed record ReviewItem(int ReviewId, int Rating, string Comment, string Author, DateTime CreatedAt, DateTime? UpdatedAt, bool IsMine);

// What the event page shows. CanReview is true for participants of an event that has started.
public sealed record EventReviews(double? AverageRating, int Count, bool CanReview, ReviewItem? Mine, IReadOnlyList<ReviewItem> Items);

public sealed record ReviewInput(int Rating, string? Comment);

// One row of the administrator's moderation list, with the author's full name.
public sealed record AdminReviewItem(
    int ReviewId, int EventId, string EventTitle, string ClubName, string Author, string Email, int Rating, string Comment, DateTime CreatedAt);
