using ShopProject.Domain.Common;

namespace ShopProject.Application.Abstractions;

/// <summary>Where uploaded files go. An interface, so that a cloud store can replace the local folder.</summary>
public interface IFileStorage
{
    /// <summary>Stores the content under a new unique name and returns that name.</summary>
    /// <exception cref="DomainException">The file type is not allowed.</exception>
    Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken ct = default);

    /// <summary>Whether this is the name of a stored file. A path is not a name.</summary>
    bool Exists(string name);
}
