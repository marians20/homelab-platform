using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace RabbitMqAdapter.Reliability;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Like <c>AddRabbitMqConsumer</c>, with delayed retries and a circuit breaker. A failed message is retried
    /// through <c>{queue}.retry</c> and goes to the DLQ after the last attempt. While the handler keeps failing,
    /// the consumer pauses and the messages wait in RabbitMQ. Call <c>AddRabbitMq</c> as well.
    /// </summary>
    /// <typeparam name="TMessage">The message type, deserialized from JSON.</typeparam>
    /// <typeparam name="THandler">The handler.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="subscription">The exchange, queue and binding to consume.</param>
    /// <param name="configure">Changes to the defaults (5 attempts, 30 s apart; pause 30 s after 5 failures in a row).</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ValidationException">The options are out of range.</exception>
    public static IServiceCollection AddReliableRabbitMqConsumer<TMessage, THandler>(
        this IServiceCollection services,
        MessageSubscription subscription,
        Action<ConsumerReliabilityOptions>? configure = null)
        where THandler : class, IMessageHandler<TMessage>
    {
        var options = Validated(new ConsumerReliabilityOptions(), configure);

        return services.AddRabbitMqConsumer<TMessage, THandler>(subscription, sp => new ReliableDeliveryStrategy(
            options,
            sp.GetService<TimeProvider>() ?? TimeProvider.System,
            sp.GetRequiredService<ILogger<ReliableDeliveryStrategy>>()));
    }

    /// <summary>
    /// Makes <see cref="IMessagePublisher"/> retry failed publishes with exponential backoff, and fail at once
    /// while the broker keeps failing. Works before or after <c>AddRabbitMq</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Changes to the defaults (3 retries from 1 s; circuit opens at 50% failures of at least 5 publishes in 30 s, for 30 s).</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ValidationException">The options are out of range.</exception>
    public static IServiceCollection AddRabbitMqPublisherReliability(this IServiceCollection services, Action<PublisherReliabilityOptions>? configure = null)
    {
        var options = Validated(new PublisherReliabilityOptions(), configure);

        services.Replace(ServiceDescriptor.Singleton<IMessagePublisher>(sp => new ReliableMessagePublisher(
            sp.GetRequiredService<RabbitMqPublisher>(),
            ReliableMessagePublisher.CreatePipeline(
                options,
                sp.GetService<TimeProvider>() ?? TimeProvider.System,
                sp.GetRequiredService<ILogger<ReliableMessagePublisher>>()))));

        return services;
    }

    private static TOptions Validated<TOptions>(TOptions options, Action<TOptions>? configure)
        where TOptions : class
    {
        configure?.Invoke(options);
        Validator.ValidateObject(options, new ValidationContext(options), validateAllProperties: true);
        return options;
    }
}
