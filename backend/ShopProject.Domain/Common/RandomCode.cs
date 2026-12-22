using System.Security.Cryptography;

namespace ShopProject.Domain.Common;

internal static class RandomCode
{
    /// <summary>Not guessable, and without characters that are easily confused, such as 0 and O.</summary>
    public static string Create(int length) => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", length);
}
