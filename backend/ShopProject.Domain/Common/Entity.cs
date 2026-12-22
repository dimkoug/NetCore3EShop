namespace ShopProject.Domain.Common;

/// <summary>Anything with an identity and a row of its own.</summary>
public abstract class Entity
{
    public int Id { get; protected set; }

    /// <summary>UTC. Set by the persistence layer.</summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>UTC. Set by the persistence layer.</summary>
    public DateTime UpdatedAt { get; private set; }
}

/// <summary>Simple editorial content without rules of its own beyond visibility flags.</summary>
public abstract class ContentEntity : Entity
{
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}
