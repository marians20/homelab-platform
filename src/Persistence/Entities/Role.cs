using Microsoft.AspNetCore.Identity;

namespace Persistence.Entities;

/// <summary>A role an account can have: Admin, User or Guest, seeded by the migration. An account has at most one.</summary>
public sealed class Role : IdentityRole<int>
{
    public const string Admin = "Admin";

    public const string User = "User";

    public const string Guest = "Guest";

    /// <summary>The roles, most rights first.</summary>
    public static readonly IReadOnlyList<string> All = [Admin, User, Guest];
}
