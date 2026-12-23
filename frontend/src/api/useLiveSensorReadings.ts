import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { apiUrl } from '../config'
import {
  appendReading,
  applyReading,
  sensorHistoriesQueryKey,
  sensorsQueryKey,
  type Sensor,
  type SensorHistoryPoint,
  type SensorReadingUpdate,
} from './sensors'

export type LiveStatus = 'connecting' | 'live' | 'offline'

/**
 * Keeps the sensor list and the loaded histories fresh with the readings the Api pushes over /hubs/sensors, and
 * reports the connection state. Sends the session cookie; it is used only inside the signed-in app.
 * Reconnects on its own; after a reconnect the list is refetched, since readings may have been missed.
 */
export function useLiveSensorReadings(): LiveStatus {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<LiveStatus>('connecting')

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl(`${apiUrl}/hubs/sensors`, { withCredentials: true })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('reading', (update: SensorReadingUpdate) => {
      queryClient.setQueryData<Sensor[]>(sensorsQueryKey, sensors => applyReading(sensors, update))
      const histories = queryClient.getQueriesData<SensorHistoryPoint[]>({ queryKey: sensorHistoriesQueryKey(update.id) })
      for (const [key] of histories) {
        const hours = key[2] as number // ['sensor-history', id, hours]
        queryClient.setQueryData<SensorHistoryPoint[]>(key, points => appendReading(points, update, hours))
      }
    })
    connection.onreconnecting(() => setStatus('connecting'))
    connection.onreconnected(() => {
      setStatus('live')
      void queryClient.invalidateQueries({ queryKey: sensorsQueryKey })
    })
    connection.onclose(() => setStatus('offline'))

    connection
      .start()
      .then(() => setStatus('live'))
      .catch(() => {
        // Also reached when the component unmounts while connecting (React StrictMode does that in development).
        if (connection.state === HubConnectionState.Disconnected) setStatus('offline')
      })

    return () => {
      void connection.stop()
    }
  }, [queryClient])

  return status
}
