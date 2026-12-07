using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <inheritdoc cref="IMessagePublisher"/>
/// <remarks>
/// Publishes through one channel with publisher confirms, one message at a time. The channel is reopened if the
/// broker closed it.
/// </remarks>
internal sealed class RabbitMqPublisher(RabbitMqConnection connection) : IMessagePublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly HashSet<string> _declaredExchanges = new(StringComparer.Ordinal);
    private IChannel? _channel;

    /// <inheritdoc />
    public async Task PublishAsync<TMessage>(string exchange, string routingKey, TMessage message, CancellationToken cancellationToken = default)
    {
        var body = MessageSerializer.Serialize(message);
        var properties = MessageSerializer.CreateProperties<TMessage>();

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetChannelAsync(cancellationToken);

            if (!_declaredExchanges.Contains(exchange))
            {
                await Topology.DeclareExchangeAsync(channel, exchange, cancellationToken);
                _declaredExchanges.Add(exchange);
            }

            await channel.BasicPublishAsync(exchange, routingKey, mandatory: false, properties, body, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        _lock.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        var options = new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
        _channel = await (await connection.GetAsync(cancellationToken)).CreateChannelAsync(options, cancellationToken);
        return _channel;
    }
}
