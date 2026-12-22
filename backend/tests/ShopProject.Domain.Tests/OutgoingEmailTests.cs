using ShopProject.Domain.Messaging;

namespace ShopProject.Domain.Tests;

public class OutgoingEmailTests
{
    private static readonly DateTime Now = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    [Fact]
    public void A_new_email_is_due_at_once()
    {
        Assert.True(new OutgoingEmail("ada@example.com", "Hello", "<p>Hi</p>", Now).NextAttemptAt <= Now);
    }

    [Fact]
    public void Every_failure_makes_the_next_attempt_wait_longer_until_it_is_given_up()
    {
        var email = new OutgoingEmail("ada@example.com", "Hello", "<p>Hi</p>", Now);
        var waits = new List<TimeSpan>();

        while (email.RecordFailure(Now)) waits.Add(email.NextAttemptAt - Now);

        Assert.Equal(TimeSpan.FromMinutes(1), waits[0]);
        Assert.Equal(waits.Order(), waits);
        Assert.Equal(waits.Distinct().Count(), waits.Count);
        // A mail server that is down overnight must not cost any messages.
        Assert.True(waits.Aggregate(TimeSpan.Zero, (sum, wait) => sum + wait) > TimeSpan.FromHours(24));
    }
}
