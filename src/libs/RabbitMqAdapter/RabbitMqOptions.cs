using System.ComponentModel.DataAnnotations;

namespace RabbitMqAdapter;

/// <summary>Connection to the RabbitMQ broker. Bound from the <c>RabbitMq</c> configuration section.</summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    /// <summary>Gets or sets the broker host name, e.g. <c>localhost</c> or <c>rabbitmq</c> in Docker.</summary>
    [Required]
    public string Host { get; set; } = string.Empty;

    /// <summary>Gets or sets the AMQP port.</summary>
    [Range(1, 65535)]
    public int Port { get; set; } = 5672;

    /// <summary>Gets or sets the virtual host.</summary>
    [Required]
    public string VirtualHost { get; set; } = "/";

    /// <summary>Gets or sets the user name.</summary>
    [Required]
    public string UserName { get; set; } = "guest";

    /// <summary>Gets or sets the password.</summary>
    [Required]
    public string Password { get; set; } = "guest";

    /// <summary>
    /// Gets or sets how long a consumer waits before trying again when the broker cannot be reached at startup.
    /// Once connected, the client reconnects by itself.
    /// </summary>
    [Range(1, 300)]
    public int ConnectRetrySeconds { get; set; } = 5;
}
