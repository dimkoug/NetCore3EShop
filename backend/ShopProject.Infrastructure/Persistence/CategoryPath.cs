namespace ShopProject.Infrastructure.Persistence;

/// <summary>
/// One row of the closure table: a category and one that is above it, at any distance. Every category also has a row with
/// itself. Read only: triggers in the database (migration CategoryClosure) work the rows out from the parents.
/// </summary>
public sealed class CategoryPath
{
    public int AncestorId { get; private set; }
    public int DescendantId { get; private set; }

    /// <summary>0 for the category itself, 1 for its parent, and so on.</summary>
    public int Depth { get; private set; }

    /// <summary>The place of the lower category among its neighbours.</summary>
    public int Order { get; private set; }
}
