import Box from '@mui/material/Box'
import Skeleton from '@mui/material/Skeleton'
import { useTheme } from '@mui/material/styles'
import Typography from '@mui/material/Typography'
import { lineClasses } from '@mui/x-charts/LineChart'
import { SparkLineChart } from '@mui/x-charts/SparkLineChart'
import { useQuery } from '@tanstack/react-query'
import { getSensorHistory, sensorHistoryQueryKey } from '../../api/sensors'

const height = 48

interface SensorSparklineProps {
  sensorId: string
  unit: string | null
  /** The current time; the chart ends there. */
  now: number
  /** The period, in hours. */
  hours?: number
}

/**
 * A small chart of the sensor's values over the last hours, with their low and high. Times the sensor was
 * unavailable are left out. New readings are appended live by useLiveSensorReadings.
 */
export function SensorSparkline({ sensorId, unit, now, hours = 24 }: SensorSparklineProps) {
  const theme = useTheme()
  const history = useQuery({
    queryKey: sensorHistoryQueryKey(sensorId, hours),
    queryFn: () => getSensorHistory(sensorId, hours),
    staleTime: 5 * 60_000,
  })

  if (history.isPending) return <Skeleton variant="rounded" height={height} aria-label="Loading history" />

  if (history.isError) {
    return (
      <Typography variant="caption" color="text.secondary" component="p" sx={{ height, alignContent: 'center' }}>
        No history: {history.error.message}
      </Typography>
    )
  }

  const points = history.data.filter((p): p is { timestamp: string; value: number } => p.value !== null)
  if (points.length === 0) {
    return (
      <Typography variant="caption" color="text.secondary" component="p" sx={{ height, alignContent: 'center' }}>
        No values in the last {hours} hours
      </Typography>
    )
  }

  // HA records a value when it changes, so the last one still holds now: carry it to the right edge.
  const end = new Date(now)
  const dates = [...points.map(p => new Date(p.timestamp)), end]
  const data = [...points.map(p => p.value), points.at(-1)!.value]
  const low = Math.min(...data)
  const high = Math.max(...data)
  const format = (v: number | null) => (v === null ? '—' : `${round(v)} ${unit ?? ''}`.trim())
  // Headroom above and below, so a steady sensor is a line in the middle rather than a full block.
  const pad = Math.max((high - low) * 0.25, 0.5)

  return (
    <Box aria-label={`Last ${hours} hours: low ${format(low)}, high ${format(high)}`}>
      <SparkLineChart
        data={data}
        height={height}
        area
        baseline="min"
        curve="linear"
        color={theme.palette.primary.main}
        showTooltip
        showHighlight
        xAxis={{ scaleType: 'time', data: dates, min: dates[0], max: end, valueFormatter: formatTime }}
        yAxis={{ min: low - pad, max: high + pad }}
        valueFormatter={format}
        margin={{ top: 4, bottom: 4, left: 0, right: 0 }}
        sx={{
          [`& .${lineClasses.area}`]: { fillOpacity: 0.12 },
          [`& .${lineClasses.line}`]: { strokeWidth: 2 },
        }}
      />
      <Typography variant="caption" color="text.secondary">
        {hours}h · low {format(low)} · high {format(high)}
      </Typography>
    </Box>
  )
}

const round = (value: number) => value.toLocaleString(undefined, { maximumFractionDigits: 1 })

const formatTime = (date: Date) => date.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' })
