namespace ShopProject.Infrastructure.Sessions;

/// <summary>A sign-in to the API that the customer has ended, although its tokens have not expired yet.</summary>
public sealed class EndedSession
{
    /// <summary>The random id that all tokens of one sign-in carry.</summary>
    public required string Id { get; init; }

    /// <summary>UTC. By then all its tokens have expired, and the entry is no longer needed.</summary>
    public DateTime Until { get; init; }
}
