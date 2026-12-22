using ShopProject.Domain.Common;

namespace ShopProject.Domain.Tests;

internal static class EntityExtensions
{
    /// <summary>Simulates the id the database would assign.</summary>
    public static T WithId<T>(this T entity, int id) where T : Entity
    {
        typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(entity, id);
        return entity;
    }
}
