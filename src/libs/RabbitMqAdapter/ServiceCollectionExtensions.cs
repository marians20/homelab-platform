using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace RabbitMqAdapter;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the broker connection and <see cref="IMessagePublisher"/>, bound to the <c>RabbitMq</c>
    /// configuration section. Configuration is validated at startup. The connection opens on first use.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="sectionName">The configuration section to bind.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddRabbitMq(this IServiceCollection services, string sectionName = RabbitMqOptions.SectionName)
    {
        services.AddOptions<RabbitMqOptions>()
            .BindConfiguration(sectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton<RabbitMqConnection>();
        services.TryAddSingleton<IMessagePublisher, RabbitMqPublisher>();

        return services;
    }

    /// <summary>
    /// Consumes <paramref name="subscription"/>'s queue in the background and hands every message to
    /// <typeparamref name="THandler"/>, resolved in its own scope per message. Declares the exchange, the queue,
    /// its binding and its dead-letter queue (<c>{queue}.dead-letter</c>). Call <see cref="AddRabbitMq"/> as well.
    /// </summary>
    /// <typeparam name="TMessage">The message type, deserialized from JSON.</typeparam>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="subscription">The exchange, queue and binding to consume.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddRabbitMqConsumer<TMessage, THandler>(this IServiceCollection services, MessageSubscription subscription)
        where THandler : class, IMessageHandler<TMessage>
    {
        ArgumentNullException.ThrowIfNull(subscription);

        services.TryAddScoped<THandler>();
        services.AddHostedService(sp => new RabbitMqConsumer<TMessage, THandler>(
            sp.GetRequiredService<RabbitMqConnection>(),
            subscription,
            new MessageDispatcher<TMessage, THandler>(
                sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<ILogger<MessageDispatcher<TMessage, THandler>>>()),
            sp.GetRequiredService<IOptions<RabbitMqOptions>>(),
            sp.GetRequiredService<ILogger<RabbitMqConsumer<TMessage, THandler>>>()));

        return services;
    }
}
