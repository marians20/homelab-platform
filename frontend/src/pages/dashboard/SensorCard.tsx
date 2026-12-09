import ThermostatIcon from '@mui/icons-material/ThermostatOutlined'
import Box from '@mui/material/Box'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import type { Sensor } from '../../api/sensors'
import { SensorSparkline } from './SensorSparkline'
import { timeAgo } from '../../utils/timeAgo'

interface SensorCardProps {
  sensor: Sensor
  /** The current time, so every card's "x minutes ago" moves together. */
  now: number
}

/** One sensor: its name, its value in large type, a chart of the last 24 hours, and why it has no value when it doesn't. */
export function SensorCard({ sensor, now }: SensorCardProps) {
  const hasValue = sensor.value !== null && sensor.status === 'Ok'
  const dimmed = sensor.missing || !sensor.enabled

  return (
    <Card component="article" aria-label={sensor.name} sx={{ height: '100%', opacity: dimmed ? 0.6 : 1 }}>
      <CardContent>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mb: 1 }}>
          <ThermostatIcon fontSize="small" color="primary" />
          <Tooltip title={sensor.entityId}>
            <Typography variant="subtitle2" noWrap sx={{ flexGrow: 1 }}>
              {sensor.name}
            </Typography>
          </Tooltip>
        </Stack>

        <Box sx={{ display: 'flex', alignItems: 'baseline', gap: 0.5, minHeight: 56 }}>
          {hasValue ? (
            <>
              <Typography variant="h3" component="p" sx={{ fontWeight: 500 }}>
                {sensor.value!.toLocaleString(undefined, { maximumFractionDigits: 1 })}
              </Typography>
              <Typography variant="h6" component="span" color="text.secondary">
                {sensor.unit}
              </Typography>
            </>
          ) : (
            <Typography variant="h3" component="p" color="text.disabled">
              —
            </Typography>
          )}
        </Box>

        {!sensor.missing && (
          <Box sx={{ mt: 1 }}>
            <SensorSparkline sensorId={sensor.id} unit={sensor.unit} now={now} />
          </Box>
        )}

        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mt: 1, minHeight: 24 }}>
          {sensor.missing && <Chip size="small" color="warning" label="Missing" />}
          {!sensor.enabled && <Chip size="small" label="Disabled" />}
          {!sensor.missing && sensor.status && sensor.status !== 'Ok' && (
            <Chip size="small" color="error" variant="outlined" label={sensor.status} />
          )}
          {hasValue && sensor.estimated && (
            <Tooltip title="The sensor reported an implausible value; this is its last good one">
              <Chip size="small" color="warning" variant="outlined" label="Estimated" />
            </Tooltip>
          )}
          {sensor.lastChanged && (
            <Typography variant="caption" color="text.secondary">
              changed {timeAgo(sensor.lastChanged, now)}
            </Typography>
          )}
        </Stack>
      </CardContent>
    </Card>
  )
}
