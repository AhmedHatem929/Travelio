using FluentValidation;

namespace Travelio.Application.Features.Auth;

public sealed record RegisterRequest(
    string Email,
    string Password,
    string FullName,
    string PreferredLanguage,
    bool ConsentAccepted);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record RefreshTokenRequest(
    string? RefreshToken);

public sealed record VerifyEmailRequest(
    Guid UserId,
    string Token);

public sealed record ResendVerificationRequest(
    string Email);

public sealed record UpdateProfileRequest(
    string FullName,
    string PreferredLanguage,
    bool ConsentAccepted);

public sealed record AssignRoleRequest(
    string Role);

public sealed record AuthResponse(
    Guid UserId,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    string? AccessToken,
    string? RefreshToken,
    DateTimeOffset ExpiresAt,
    string? EmailVerificationStatus);

public sealed record RegistrationResponse(
    Guid UserId,
    string Email,
    string EmailVerificationStatus);

public sealed record GuestSessionResponse(
    string GuestToken,
    DateTimeOffset IssuedAt,
    string Notice);

public sealed record UserProfileDto(
    Guid UserId,
    string Email,
    string FullName,
    string PreferredLanguage,
    bool EmailConfirmed,
    bool ConsentAccepted,
    DateTimeOffset? ConsentAcceptedAt,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt);

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.PreferredLanguage).NotEmpty().Must(l => l is "en" or "ar")
            .WithMessage("Supported languages are 'en' and 'ar'.");
        RuleFor(x => x.ConsentAccepted).Equal(true)
            .WithMessage("Privacy and terms consent must be accepted to register.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.PreferredLanguage).NotEmpty().Must(l => l is "en" or "ar");
    }
}

public sealed class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty();
    }
}

public sealed class ResendVerificationRequestValidator : AbstractValidator<ResendVerificationRequest>
{
    public ResendVerificationRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

public sealed class AssignRoleRequestValidator : AbstractValidator<AssignRoleRequest>
{
    public AssignRoleRequestValidator()
    {
        RuleFor(x => x.Role).NotEmpty().MaximumLength(50);
    }
}
