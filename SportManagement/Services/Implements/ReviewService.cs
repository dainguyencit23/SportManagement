using Microsoft.EntityFrameworkCore;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Reviews;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class ReviewService : IReviewService
    {
        private const string AdminRole = "Admin";
        private const int MaxCommentLength = 255;

        private readonly IReviewRepository _reviewRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly ISportCenterRepository _sportCenterRepository;
        private readonly IUserRepository _userRepository;
        private readonly ILogger<ReviewService> _logger;

        public ReviewService(IReviewRepository reviewRepository, IBookingRepository bookingRepository, ISportCenterRepository sportCenterRepository, IUserRepository userRepository, ILogger<ReviewService> logger)
        {
            _reviewRepository = reviewRepository;
            _bookingRepository = bookingRepository;
            _sportCenterRepository = sportCenterRepository;
            _userRepository = userRepository;
            _logger = logger;
        }

        public async Task<ReviewResponseDto?> GetByIdAsync(Guid reviewId)
        {
            var review = await _reviewRepository.GetByIdAsync(reviewId);
            return review == null ? null : ToDto(review);
        }

        public async Task<PagedResultDto<ReviewResponseDto>> SearchAsync(Guid? sportCenterId, int? rating, string? keyword, PaginationParams parameters)
        {
            EnsureRatingFilterIsValid(rating);

            var (items, total) = await _reviewRepository.SearchAsync(sportCenterId, rating, keyword?.Trim(), parameters.PageNumber, parameters.PageSize);

            return new PagedResultDto<ReviewResponseDto>(items.Select(r => ToDto(r)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<PagedResultDto<ReviewResponseDto>> GetMineAsync(Guid userId, PaginationParams parameters)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("Invalid user ID.");

            var (items, total) = await _reviewRepository.GetByUserAsync(userId, parameters.PageNumber, parameters.PageSize);
            return new PagedResultDto<ReviewResponseDto>(items.Select(r => ToDto(r)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public Task<RatingSummary> GetRatingSummaryAsync(Guid sportCenterId)
        {
            if (sportCenterId == Guid.Empty)
                throw new ArgumentException("Invalid sport center ID.");

            return _reviewRepository.GetRatingSummaryAsync(sportCenterId);
        }

        public async Task<ReviewResponseDto> CreateAsync(Guid userId, CreateReviewDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var user = await EnsureUserIsActiveAsync(userId);

            if (!request.BookingId.HasValue || request.BookingId.Value == Guid.Empty)
                throw new ArgumentException("Booking is required.");

            var (rating, comment) = ValidateContent(request.Rating, request.Comment);

            var booking = await _bookingRepository.GetByIdAsync(request.BookingId.Value);
            if (booking == null || booking.UserId != userId)
                throw new KeyNotFoundException("Booking not found.");

            if (booking.Status != BookingStatus.Completed)
                throw new InvalidOperationException("Only a Completed booking can be reviewed.");

            var sportCenterId = booking.Field?.SportCenterId ?? throw new InvalidOperationException("The booking has no sport center.");

            if (await _reviewRepository.ExistsForBookingAsync(booking.Id))
                throw new InvalidOperationException("This booking has already been reviewed.");

            var review = new Reviews
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                SportCenterId = sportCenterId,
                BookingId = booking.Id,
                Rating = rating,
                Comment = comment,
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                await _reviewRepository.AddAsync(review);
            }
            catch (DbUpdateException)
            {
                if (await _reviewRepository.ExistsForBookingAsync(booking.Id))
                    throw new InvalidOperationException("This booking has already been reviewed.");
                throw;
            }

            return ToDto(review, user);
        }

        public async Task<ReviewResponseDto> UpdateAsync(Guid reviewId, Guid userId, UpdateReviewDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var user = await EnsureUserIsActiveAsync(userId);

            var review = await _reviewRepository.GetByIdAndUserAsync(reviewId, userId) ?? throw new KeyNotFoundException("Review not found or you do not own this review.");

            var (rating, comment) = ValidateContent(request.Rating, request.Comment);

            review.Rating = rating;
            review.Comment = comment;

            await _reviewRepository.UpdateAsync(review);
            return ToDto(review, user);
        }

        public async Task DeleteAsync(Guid reviewId, Guid userId)
        {
            await EnsureUserIsActiveAsync(userId);

            var review = await _reviewRepository.GetByIdAndUserAsync(reviewId, userId) ?? throw new KeyNotFoundException("Review not found or you do not own this review.");

            await _reviewRepository.DeleteAsync(review.Id);
        }

        public async Task<PagedResultDto<ReviewResponseDto>> GetBySportCenterForOwnerAsync(Guid sportCenterId, Guid ownerId, int? rating, string? keyword, PaginationParams parameters)
        {
            await RoleGuard.RequireActiveAsync(_userRepository, ownerId, "Owner", "Your account is not approved to view sport center reviews.");
            EnsureRatingFilterIsValid(rating);

            _ = await _sportCenterRepository.GetByIdAndOwnerAsync(sportCenterId, ownerId) ?? throw new KeyNotFoundException("Sport center not found or you do not own this center.");

            var (items, total) = await _reviewRepository.SearchAsync(sportCenterId, rating, keyword?.Trim(), parameters.PageNumber, parameters.PageSize);

            return new PagedResultDto<ReviewResponseDto>(items.Select(r => ToDto(r)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task ModerateDeleteAsync(Guid reviewId, Guid adminId)
        {
            await EnsureAdminAsync(adminId);

            var review = await _reviewRepository.GetByIdAsync(reviewId) ?? throw new KeyNotFoundException("Review not found.");

            await _reviewRepository.DeleteAsync(review.Id);
            _logger.LogInformation("Admin {AdminId} deleted review {ReviewId} of user {UserId}.", adminId, review.Id, review.UserId);
        }


        private static (int Rating, string? Comment) ValidateContent(int rating, string? comment)
        {
            if (rating < 1 || rating > 5)
                throw new ArgumentException("Rating must be between 1 and 5.");

            comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
            if (comment != null && comment.Length > MaxCommentLength)
                throw new ArgumentException($"Comment must be at most {MaxCommentLength} characters.");

            return (rating, comment);
        }

        private static void EnsureRatingFilterIsValid(int? rating)
        {
            if (rating.HasValue && (rating.Value < 1 || rating.Value > 5))
                throw new ArgumentException("Rating filter must be between 1 and 5.");
        }

        private async Task<Users> EnsureUserIsActiveAsync(Guid userId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("Invalid user ID.");

            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null || user.Status != UserStatus.Active)
                throw new UnauthorizedAccessException("Your account is not allowed to perform this action.");

            return user;
        }

        private async Task EnsureAdminAsync(Guid adminId)
        {
            var user = await EnsureUserIsActiveAsync(adminId);

            var isAdmin = user.UserRoles.Any(ur => ur.Role != null && string.Equals(ur.Role.RoleName, AdminRole, StringComparison.OrdinalIgnoreCase));

            if (!isAdmin)
                throw new UnauthorizedAccessException("Only an administrator can moderate reviews.");
        }

        private static ReviewResponseDto ToDto(Reviews r, Users? fallbackUser = null)
        {
            var user = r.User ?? fallbackUser;

            return new ReviewResponseDto
            {
                Id = r.Id,
                SportCenterId = r.SportCenterId,
                BookingId = r.BookingId,
                UserId = r.UserId,
                UserName = user?.Name ?? string.Empty,
                UserAvatarUrl = user?.AvatarUrl,
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt
            };
        }
    }
}