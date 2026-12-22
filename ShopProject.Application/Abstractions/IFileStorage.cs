using ShopProject.Domain.Common;

namespace ShopProject.Application.Abstractions;

public interface IFileStorage
{
    /// <summary>Stores the content under a new unique name and returns that name.</summary>
    /// <exception cref="DomainException">The file type is not allowed.</exception>
    Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken ct = default);
}
