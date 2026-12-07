import RadarIcon from '@mui/icons-material/RadarOutlined'
import RefreshIcon from '@mui/icons-material/Refresh'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Grid from '@mui/material/Grid'
import IconButton from '@mui/material/IconButton'
import Snackbar from '@mui/material/Snackbar'
import Stack from '@mui/material/Stack'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useState } from 'react'
import { discoverSensors, getSensors, sensorsQueryKey, type DiscoveryResult, type Sensor } from '../../api/sensors'
import { useLiveSensorReadings } from '../../api/useLiveSensorReadings'
import { Loader } from '../../components/Loader'
import { LiveIndicator } from './LiveIndicator'
import { SensorCard } from './SensorCard'

const noArea = 'No area'

/** The landing page: every catalog sensor and its current value, grouped by area and updated live. */
export function DashboardPage() {
  const queryClient = useQueryClient()
  const sensors = useQuery({ queryKey: sensorsQueryKey, queryFn: getSensors })
  const live = useLiveSensorReadings()
  const now = useNow(30_000)
  const [discovered, setDiscovered] = useState<DiscoveryResult | null>(null)

  const discover = useMutation({
    mutationFn: discoverSensors,
    onSuccess: result => {
      setDiscovered(result)
      void queryClient.invalidateQueries({ queryKey: sensorsQueryKey })
    },
  })

  const areas = useMemo(() => groupByArea(sensors.data ?? []), [sensors.data])

  return (
    <>
      <Stack direction="row" spacing={2} useFlexGap sx={{ alignItems: 'center', mb: 3, flexWrap: 'wrap' }}>
        <Typography variant="h5" component="h1" sx={{ flexGrow: 1 }}>
          Dashboard
        </Typography>
        <LiveIndicator status={live} />
        <Tooltip title="Reload values">
          <span>
            <IconButton aria-label="Reload values" onClick={() => void sensors.refetch()} disabled={sensors.isFetching}>
              <RefreshIcon />
            </IconButton>
          </span>
        </Tooltip>
        <Button
          variant="contained"
          startIcon={<RadarIcon />}
          loading={discover.isPending}
          onClick={() => discover.mutate()}
        >
          Discover sensors
        </Button>
      </Stack>

      {discover.isError && (
        <Alert severity="error" sx={{ mb: 2 }} onClose={() => discover.reset()}>
          Discovery failed: {discover.error.message}
        </Alert>
      )}

      {sensors.isPending ? (
        <Loader label="Reading sensors…" />
      ) : sensors.isError ? (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void sensors.refetch()}>
              Retry
            </Button>
          }
        >
          Could not load the sensors: {sensors.error.message}
        </Alert>
      ) : areas.length === 0 ? (
        <Alert severity="info">No sensors yet. Run a discovery to find the temperature sensors in Home Assistant.</Alert>
      ) : (
        <Stack spacing={4}>
          {areas.map(([area, list]) => (
            <Box component="section" key={area} aria-label={area}>
              <Typography variant="overline" component="h2" color="text.secondary">
                {area}
              </Typography>
              <Grid container spacing={2}>
                {list.map(sensor => (
                  <Grid key={sensor.id} size={{ xs: 12, sm: 6, lg: 4, xl: 3 }}>
                    <SensorCard sensor={sensor} now={now} />
                  </Grid>
                ))}
              </Grid>
            </Box>
          ))}
        </Stack>
      )}

      <Snackbar
        open={discovered !== null}
        autoHideDuration={6000}
        onClose={() => setDiscovered(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert severity="success" variant="filled" onClose={() => setDiscovered(null)}>
          {discovered && describe(discovered)}
        </Alert>
      </Snackbar>
    </>
  )
}

function groupByArea(sensors: Sensor[]): [string, Sensor[]][] {
  const groups = new Map<string, Sensor[]>()
  for (const sensor of sensors) {
    const area = sensor.area ?? noArea
    groups.set(area, [...(groups.get(area) ?? []), sensor])
  }
  return [...groups].sort(([a], [b]) => (a === noArea ? 1 : b === noArea ? -1 : a.localeCompare(b)))
}

function describe({ added, updated, missing, total }: DiscoveryResult): string {
  if (added + updated + missing === 0) return `Discovery done: no changes, ${total} sensors.`
  return `Discovery done: ${added} added, ${updated} updated, ${missing} missing, ${total} sensors.`
}

/** The current time, refreshed every `intervalMs`. */
function useNow(intervalMs: number): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), intervalMs)
    return () => clearInterval(timer)
  }, [intervalMs])
  return now
}
