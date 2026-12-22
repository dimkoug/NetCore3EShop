namespace ShopProject.Application.Common;

/// <summary>The roles of ASP.NET Identity. Both are created by the migrator.</summary>
public static class Roles
{
    /// <summary>Customers. Everyone who registers gets this role.</summary>
    public const string Client = "Client";

    /// <summary>Manages the shop. Accounts are only created by the migrator, never by registering.</summary>
    public const string Owner = "Owner";
}
