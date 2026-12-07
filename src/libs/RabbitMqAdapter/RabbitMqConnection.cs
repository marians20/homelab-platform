using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <summary>
/// The application's single connection to the broker, opened on first use. After that the client recovers the
/// connection, its channels and its consumers by itself when the broker comes back.
/// </summary>
internal sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            return _connection ??= await CreateFactory(options.Value).CreateConnectionAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }

    private static ConnectionFactory CreateFactory(RabbitMqOptions options) => new()
    {
        HostName = options.Host,
        Port = options.Port,
        VirtualHost = options.VirtualHost,
        UserName = options.UserName,
        Password = options.Password,
        ClientProvidedName = AppDomain.CurrentDomain.FriendlyName,
        AutomaticRecoveryEnabled = true,
        TopologyRecoveryEnabled = true,
    };
}
