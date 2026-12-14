namespace Travelio.Infrastructure.Identity;

public static class RoleConstants
{
    public const string Traveler = "Traveler";
    public const string Provider = "Provider";
    public const string Editor = "Editor";
    public const string Moderator = "Moderator";
    public const string Admin = "Admin";

    public static readonly string[] AllRoles =
    [
        Traveler,
        Provider,
        Editor,
        Moderator,
        Admin
    ];
}
