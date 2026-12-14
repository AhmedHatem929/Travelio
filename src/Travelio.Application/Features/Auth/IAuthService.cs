using Travelio.Application.Common.Models;

namespace Travelio.Application.Features.Auth;

public interface IAuthService
{
    Task<RegistrationResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task RevokeRefreshTokenAsync(string? refreshToken, CancellationToken cancellationToken = default);
    Task<bool> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default);
    Task RequestEmailVerificationAsync(string email, CancellationToken cancellationToken = default);
    GuestSessionResponse IssueGuestSession();
    Task<UserProfileDto> GetCurrentUserProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto> UpdateCurrentUserProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task DeleteCurrentUserAccountAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PagedResult<UserProfileDto>> ListUsersAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
    Task<UserProfileDto> AssignRoleAsync(Guid targetUserId, string role, CancellationToken cancellationToken = default);
}
