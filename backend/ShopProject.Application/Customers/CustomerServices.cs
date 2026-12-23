using System.ComponentModel;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Domain.Common;
using ShopProject.Domain.Customers;

namespace ShopProject.Application.Customers;

public sealed record AccountModel(
    int Points, decimal Credit, string ReferralCode, DateOnly? Birthday, IReadOnlyList<string> Groups, bool WantsNews);

/// <summary>The benefits that belong to an account of ASP.NET Identity.</summary>
public interface IAccountService
{
    /// <summary>To be called before an account is created, so that a wrong code does not leave half an account.</summary>
    /// <exception cref="DomainException">Nobody has this referral code, or the birthday is impossible.</exception>
    Task ValidateAsync(DateOnly? birthday, string? referralCode, CancellationToken ct = default);

    Task RegisterAsync(
        string userId, string email, DateOnly? birthday, string? referralCode, bool wantsNews = false, CancellationToken ct = default);
    Task<AccountModel> GetAsync(string userId, string email, CancellationToken ct = default);
    Task EnterBirthdayAsync(string userId, string email, DateOnly birthday, CancellationToken ct = default);

    /// <summary>Whether to send emails about offers.</summary>
    Task ChooseNewsAsync(string userId, string email, bool wanted, CancellationToken ct = default);

    /// <summary>With the key from the link in such an email.</summary>
    /// <exception cref="DomainException">Nobody has this key.</exception>
    Task StopNewsAsync(string key, CancellationToken ct = default);

    /// <summary>To be called when the account gets another address.</summary>
    Task ChangeEmailAsync(string userId, string email, CancellationToken ct = default);

    /// <summary>What the customer kept at checkout, the last one first.</summary>
    Task<IReadOnlyList<SavedAddress>> ListAddressesAsync(string userId, CancellationToken ct = default);

    /// <returns>False when this customer has no such address.</returns>
    Task<bool> RemoveAddressAsync(string userId, int id, CancellationToken ct = default);
}

public sealed class AccountService(
    ICustomerRepository customers, IUnitOfWork unitOfWork, ShopSettings settings, TimeProvider clock) : IAccountService
{
    public async Task ValidateAsync(DateOnly? birthday, string? referralCode, CancellationToken ct = default)
    {
        new Customer("-", "-").CorrectBirthday(birthday, settings.Today(clock));
        await FindReferrerAsync(referralCode, ct);
    }

    public async Task RegisterAsync(
        string userId, string email, DateOnly? birthday, string? referralCode, bool wantsNews = false, CancellationToken ct = default)
    {
        var customer = new Customer(userId, email, (await FindReferrerAsync(referralCode, ct))?.Id);
        customer.CorrectBirthday(birthday, settings.Today(clock));
        customer.ChooseNews(wantsNews);
        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<AccountModel> GetAsync(string userId, string email, CancellationToken ct = default)
    {
        var c = await FindOrAddAsync(userId, email, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return new AccountModel(c.Points, c.Credit, c.ReferralCode, c.Birthday,
            c.GroupsWith(await customers.FindLevelAsync(c.Id, clock.GetUtcNow().UtcDateTime, ct)), c.WantsNews);
    }

    public async Task EnterBirthdayAsync(string userId, string email, DateOnly birthday, CancellationToken ct = default)
    {
        (await FindOrAddAsync(userId, email, ct)).EnterBirthday(birthday, settings.Today(clock));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public Task ChooseNewsAsync(string userId, string email, bool wanted, CancellationToken ct = default) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            (await FindOrAddAsync(userId, email, ct)).ChooseNews(wanted);
            await unitOfWork.SaveChangesAsync(ct);
            return wanted;
        }, ct);

    public Task StopNewsAsync(string key, CancellationToken ct = default) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            var customer = await customers.FindByNewsKeyAsync(key, ct)
                           ?? throw new DomainException("This link does not work. Sign in and turn the emails off in your account.");
            customer.ChooseNews(false);
            await unitOfWork.SaveChangesAsync(ct);
            return key;
        }, ct);

    public async Task ChangeEmailAsync(string userId, string email, CancellationToken ct = default)
    {
        if (await customers.FindByUserAsync(userId, ct) is not { } customer) return;
        customer.ChangeEmail(email);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SavedAddress>> ListAddressesAsync(string userId, CancellationToken ct = default) =>
        await customers.ListAddressesAsync(userId, ct);

    public async Task<bool> RemoveAddressAsync(string userId, int id, CancellationToken ct = default)
    {
        if ((await customers.ListAddressesAsync(userId, ct)).Find(a => a.Id == id) is not { } address) return false;
        customers.Remove(address);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Accounts can also come from elsewhere, such as a sign-in with another service.</summary>
    private async Task<Customer> FindOrAddAsync(string userId, string email, CancellationToken ct)
    {
        if (await customers.FindByUserAsync(userId, ct) is { } known) return known;
        var customer = new Customer(userId, email);
        customers.Add(customer);
        return customer;
    }

    private async Task<Customer?> FindReferrerAsync(string? code, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(code) ? null
            : await customers.FindByReferralCodeAsync(code.Trim().ToUpperInvariant(), ct)
              ?? throw new DomainException("This referral code is not known.");
}

/// <summary>For the owner's customer screens.</summary>
public class CustomerModel : IModel
{
    public int Id { get; set; }
    public string? Email { get; set; }

    [DisplayName("Groups, separated by commas")] public string? Groups { get; set; }
    public DateOnly? Birthday { get; set; }
    public int Points { get; set; }
    public decimal Credit { get; set; }
    [DisplayName("Add points (or take them with a minus)")] public int PointsChange { get; set; }
    [DisplayName("Add credit (or take it with a minus)")] public decimal CreditChange { get; set; }
    [DisplayName("Orders")] public int OrderCount { get; set; }
}

public sealed class CustomerMapper(ShopSettings settings, TimeProvider clock) : IEntityMapper<Customer, CustomerModel>
{
    public CustomerModel ToModel(Customer e) => new()
    {
        Id = e.Id, Email = e.Email, Groups = string.Join(", ", e.Groups), Birthday = e.Birthday, Points = e.Points,
        Credit = e.Credit, OrderCount = e.OrderCount
    };

    public Task<Customer> CreateAsync(CustomerModel m, CancellationToken ct) =>
        throw new DomainException("Customers register themselves.");

    public Task ApplyAsync(CustomerModel m, Customer e, CancellationToken ct)
    {
        e.SetGroups((m.Groups ?? "").Split(','));
        e.CorrectBirthday(m.Birthday, settings.Today(clock));
        e.ChangeBalance(m.PointsChange, m.CreditChange);
        return Task.CompletedTask;
    }
}
