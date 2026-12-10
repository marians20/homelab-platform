using System.Runtime.CompilerServices;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.WebSockets;

namespace HomeAssistantBridge;

/// <summary>
/// Watches sensors through Home Assistant's <c>subscribe_entities</c> WebSocket subscription, limited to their entities.
/// Home Assistant sends the current state of each first, then only what changes.
/// </summary>
internal sealed class HomeAssistantSensorStream(
    HomeAssistantWebSocketClient webSocket,
    HomeAssistantSensorReader reader,
    PlausibleSensorReader plausibility) : ISensorReadingStream
{
    /// <inheritdoc />
    public async IAsyncEnumerable<SensorReading> WatchAsync(
        IReadOnlyCollection<SensorId> ids,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var wanted = ids.Distinct().ToList();
        if (wanted.Count == 0)
        {
            yield break;
        }

        // Two logical ids may name the same entity.
        var sensorsOf = (await reader.ResolveEntityIdsAsync(wanted, cancellationToken))
            .GroupBy(e => e.Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Key).ToList(), StringComparer.Ordinal);

        var states = new EntityStates();
        var events = webSocket.SubscribeAsync(
            "subscribe_entities",
            writer =>
            {
                writer.WriteStartArray("entity_ids");
                foreach (var entityId in sensorsOf.Keys)
                {
                    writer.WriteStringValue(entityId);
                }

                writer.WriteEndArray();
            },
            cancellationToken);

        await foreach (var message in events)
        {
            var readings = states.Apply(message)
                .Where(s => sensorsOf.ContainsKey(s.EntityId))
                .SelectMany(s => sensorsOf[s.EntityId].Select(id => HaStateMapper.ToReading(id, s)))
                .ToList();
            if (readings.Count == 0)
            {
                continue;
            }

            foreach (var reading in await plausibility.CheckAsync(readings, cancellationToken))
            {
                yield return reading;
            }
        }
    }
}
