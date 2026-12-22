namespace ShopProject.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, string name) =>
        string.IsNullOrWhiteSpace(value) ? throw new DomainException($"{name} is required.") : value.Trim();

    public static int Reference(int id, string name) =>
        id > 0 ? id : throw new DomainException($"{name} is required.");

    /// <summary>Validates an amount of money and rounds it to cents.</summary>
    public static decimal Money(decimal amount, string name) =>
        amount < 0
            ? throw new DomainException($"{name} cannot be negative.")
            : Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
