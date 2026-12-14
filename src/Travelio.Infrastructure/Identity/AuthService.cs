using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Application.Features.Auth;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;

namespace Travelio.Infrastructure.Identity;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IApplicationDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly IEmailService _emailService;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogger _audit;
    private readonly JwtOptions _jwtOptions;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        IApplicationDbContext db,
        ITokenService tokenService,
        IEmailService emailService,
        IDateTimeProvider clock,
        IAuditLogger audit,
        IOptions<JwtOptions> jwtOptions)
    {
        _userManager = userManager;
        _db = db;
        _tokenService = tokenService;
        _emailService = emailService;
        _clock = clock;
        _audit = audit;
        _jwtOptions = jwtOptions.Value;
    }

    public async Task<RegistrationResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var existing = await _userManager.FindByEmailAsync(email);
        if (existing is not null && !existing.IsDeleted)
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var now = _clock.UtcNow;
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            PreferredLanguage = request.PreferredLanguage.Trim().ToLowerInvariant(),
            ConsentAccepted = request.ConsentAccepted,
            ConsentAcceptedAt = request.ConsentAccepted ? now : null,
            CreatedAt = now
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            throw CreateValidationException(createResult.Errors);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, RoleConstants.Traveler);
        if (!roleResult.Succeeded)
        {
            var cleanupResult = await _userManager.DeleteAsync(user);
            var roleErrors = string.Join(", ", roleResult.Errors.Select(error => error.Code));
            var cleanupErrors = cleanupResult.Succeeded
                ? string.Empty
                : $"; account cleanup errors: {string.Join(", ", cleanupResult.Errors.Select(error => error.Code))}";
            throw new InvalidOperationException(
                $"Failed to assign the default Traveler role ({roleErrors}){cleanupErrors}.");
        }

        var verifyToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var emailStatus = await _emailService.SendAsync(
            new EmailMessage(
                user.Email!,
                "Verify your Travelio account",
                $"Use this verification token for user {user.Id}: {verifyToken}"),
            cancellationToken);

        return new RegistrationResponse(user.Id, user.Email!, emailStatus.ToString());
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || user.IsDeleted)
        {
            throw new DomainException("Invalid email or password.");
        }

        var valid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!valid)
        {
            throw new DomainException("Invalid email or password.");
        }

        if (!user.EmailConfirmed)
        {
            throw new DomainException("Confirm your email address before signing in.");
        }

        return await IssueAuthResponseAsync(user, null, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new DomainException("Refresh token is required.");
        }

        var hash = _tokenService.HashToken(request.RefreshToken);
        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken)
            ?? throw new DomainException("Invalid refresh token.");

        if (!stored.IsActive)
        {
            throw new DomainException("Refresh token is expired or revoked.");
        }

        var user = await _userManager.FindByIdAsync(stored.UserId.ToString())
            ?? throw new DomainException("Account not found.");

        if (user.IsDeleted)
        {
            throw new DomainException("Account is no longer active.");
        }

        if (!user.EmailConfirmed)
        {
            throw new DomainException("Confirm your email address before refreshing your session.");
        }

        stored.RevokedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return await IssueAuthResponseAsync(user, null, cancellationToken);
    }

    public async Task RevokeRefreshTokenAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = _tokenService.HashToken(refreshToken);
        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

        if (stored is null || !stored.IsActive)
        {
            return;
        }

        stored.RevokedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(request.UserId.ToString())
            ?? throw new NotFoundException(nameof(ApplicationUser), request.UserId);

        var result = await _userManager.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded)
        {
            throw new DomainException("Invalid or expired email verification token.");
        }

        return true;
    }

    public async Task RequestEmailVerificationAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim().ToLowerInvariant());
        if (user is null || user.IsDeleted || user.EmailConfirmed)
        {
            return;
        }

        var verifyToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await _emailService.SendAsync(
            new EmailMessage(
                user.Email!,
                "Verify your Travelio account",
                $"Use this verification token for user {user.Id}: {verifyToken}"),
            cancellationToken);
    }

    public GuestSessionResponse IssueGuestSession()
    {
        var (plain, _) = _tokenService.GenerateOpaqueToken();
        return new GuestSessionResponse(
            plain,
            _clock.UtcNow,
            "Pass this token in the X-Guest-Token header to create, view, and edit temporary guest itineraries without signing in.");
    }

    public async Task<UserProfileDto> GetCurrentUserProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        if (user.IsDeleted)
        {
            throw new NotFoundException(nameof(ApplicationUser), userId);
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        return MapProfile(user, roles);
    }

    public async Task<UserProfileDto> UpdateCurrentUserProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        user.FullName = request.FullName.Trim();
        user.PreferredLanguage = request.PreferredLanguage.Trim().ToLowerInvariant();
        if (request.ConsentAccepted && !user.ConsentAccepted)
        {
            user.ConsentAccepted = true;
            user.ConsentAcceptedAt = _clock.UtcNow;
        }

        EnsureIdentitySucceeded(await _userManager.UpdateAsync(user));
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        return MapProfile(user, roles);
    }

    public async Task DeleteCurrentUserAccountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        var now = _clock.UtcNow;
        user.IsDeleted = true;
        user.DeletedAt = now;
        user.Email = $"deleted-{user.Id:N}@redacted.invalid";
        user.NormalizedEmail = user.Email.ToUpperInvariant();
        user.UserName = user.Email;
        user.NormalizedUserName = user.Email.ToUpperInvariant();
        user.FullName = "Deleted User";

        EnsureIdentitySucceeded(await _userManager.UpdateAsync(user));

        var activeTokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var t in activeTokens)
        {
            t.RevokedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("User.SelfDeleted", nameof(ApplicationUser), userId.ToString(),
            new { DeletedAt = now }, cancellationToken);
    }

    public async Task<PagedResult<UserProfileDto>> ListUsersAsync(
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var query = _userManager.Users.Where(u => !u.IsDeleted).OrderBy(u => u.CreatedAt);
        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .Skip((pagination.NormalizedPage - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        var result = new List<UserProfileDto>(users.Count);
        foreach (var u in users)
        {
            var roles = (await _userManager.GetRolesAsync(u)).ToList();
            result.Add(MapProfile(u, roles));
        }

        return new PagedResult<UserProfileDto>(result, total, pagination.NormalizedPage, pagination.PageSize);
    }

    public async Task<UserProfileDto> AssignRoleAsync(
        Guid targetUserId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var matchedRole = RoleConstants.AllRoles.FirstOrDefault(r => string.Equals(r, role.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainException($"Unknown role '{role}'. Allowed roles: {string.Join(", ", RoleConstants.AllRoles)}");

        var user = await _userManager.FindByIdAsync(targetUserId.ToString())
            ?? throw new NotFoundException(nameof(ApplicationUser), targetUserId);

        if (matchedRole == RoleConstants.Provider &&
            !await _db.Providers.AnyAsync(provider =>
                provider.UserId == targetUserId &&
                provider.ApplicationStatus == ProviderApplicationStatus.Approved &&
                provider.VerificationStatus == VerificationStatus.Verified,
                cancellationToken))
        {
            throw new ForbiddenException("Provider role requires an approved and verified application.");
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (!currentRoles.Contains(matchedRole))
        {
            EnsureIdentitySucceeded(await _userManager.AddToRoleAsync(user, matchedRole));
        }

        var updatedRoles = (await _userManager.GetRolesAsync(user)).ToList();
        await _audit.LogAsync("User.RoleAssigned", nameof(ApplicationUser), user.Id.ToString(),
            new { AssignedRole = matchedRole, AllRoles = updatedRoles }, cancellationToken);

        return MapProfile(user, updatedRoles);
    }

    private async Task<AuthResponse> IssueAuthResponseAsync(
        ApplicationUser user,
        string? emailVerificationStatus,
        CancellationToken cancellationToken)
    {
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var jwt = _tokenService.GenerateJwtToken(user.Id, user.Email!, roles);
        var (plainRefresh, hashRefresh) = _tokenService.GenerateOpaqueToken();
        var now = _clock.UtcNow;

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = hashRefresh,
            CreatedAt = now,
            ExpiresAt = now.AddDays(_jwtOptions.RefreshTokenDays)
        });
        await _db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            user.Id,
            user.Email!,
            user.FullName,
            roles,
            jwt,
            plainRefresh,
            now.AddMinutes(_jwtOptions.AccessTokenMinutes),
            emailVerificationStatus);
    }

    private static void EnsureIdentitySucceeded(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Identity operation failed: {string.Join(", ", result.Errors.Select(error => error.Code))}");
    }

    private static AppValidationException CreateValidationException(IEnumerable<IdentityError> identityErrors)
    {
        var errors = identityErrors
            .GroupBy(error => error.Code)
            .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
        return new AppValidationException(errors);
    }

    private static UserProfileDto MapProfile(ApplicationUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.Email ?? string.Empty, u.FullName, u.PreferredLanguage,
            u.EmailConfirmed, u.ConsentAccepted, u.ConsentAcceptedAt, roles, u.CreatedAt);
}
