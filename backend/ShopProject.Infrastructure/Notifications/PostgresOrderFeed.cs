using System.Runtime.CompilerServices;
using System.Text.Json;
using Npgsql;
using ShopProject.Application.Abstractions;

namespace ShopProject.Infrastructure.Notifications;

internal sealed class PostgresOrderFeed(string connectionString) : IOrderFeed
{
    public async IAsyncEnumerable<OrderPlaced> ListenAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);

        // One wait can deliver several messages.
        var received = new Queue<string>();
        connection.Notification += (_, e) => received.Enqueue(e.Payload);
        await using (var listen = new NpgsqlCommand($"LISTEN {PostgresOrderNotifier.Channel}", connection))
            await listen.ExecuteNonQueryAsync(ct);

        while (true)
        {
            while (received.TryDequeue(out var message))
                yield return JsonSerializer.Deserialize<OrderPlaced>(message)!;
            await connection.WaitAsync(ct);
        }
    }
}
