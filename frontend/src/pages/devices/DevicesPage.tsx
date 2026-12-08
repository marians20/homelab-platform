import SearchIcon from '@mui/icons-material/Search'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import FormControlLabel from '@mui/material/FormControlLabel'
import Grid from '@mui/material/Grid'
import InputAdornment from '@mui/material/InputAdornment'
import Stack from '@mui/material/Stack'
import Switch from '@mui/material/Switch'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { devicesQueryKey, getDevices, type Device } from '../../api/devices'
import { Loader } from '../../components/Loader'
import { groupByArea } from '../../utils/groupByArea'
import { DeviceCard } from './DeviceCard'
import { DeviceDetailsPanel } from './DeviceDetailsPanel'
import { deviceKind } from './deviceKinds'

/** Every Home Assistant device, grouped by area, with an icon for what it is. A click shows its entities. */
export function DevicesPage() {
  const devices = useQuery({ queryKey: devicesQueryKey, queryFn: getDevices, staleTime: 60_000 })
  const [search, setSearch] = useState('')
  const [showSystem, setShowSystem] = useState(false)
  const [selected, setSelected] = useState<Device | null>(null)

  const visible = useMemo(() => {
    const term = search.trim().toLowerCase()
    return (devices.data ?? []).filter(
      device =>
        (showSystem || !deviceKind(device).system) &&
        (term === '' ||
          [device.name, device.manufacturer, device.model, device.area, deviceKind(device).label].some(text =>
            text?.toLowerCase().includes(term),
          )),
    )
  }, [devices.data, search, showSystem])

  const areas = useMemo(() => groupByArea(visible), [visible])

  return (
    <>
      <Stack direction="row" spacing={2} useFlexGap sx={{ alignItems: 'center', mb: 3, flexWrap: 'wrap' }}>
        <Typography variant="h5" component="h1" sx={{ flexGrow: 1 }}>
          Devices
          {devices.data && (
            <Typography component="span" variant="body1" color="text.secondary" sx={{ ml: 1 }}>
              {visible.length} of {devices.data.length}
            </Typography>
          )}
        </Typography>
        <FormControlLabel
          control={<Switch checked={showSystem} onChange={(_, checked) => setShowSystem(checked)} />}
          label="Show system"
        />
        <TextField
          size="small"
          placeholder="Search devices"
          value={search}
          onChange={e => setSearch(e.target.value)}
          slotProps={{
            htmlInput: { 'aria-label': 'Search devices' },
            input: {
              startAdornment: (
                <InputAdornment position="start">
                  <SearchIcon fontSize="small" />
                </InputAdornment>
              ),
            },
          }}
        />
      </Stack>

      {devices.isPending ? (
        <Loader label="Asking Home Assistant for its devices…" />
      ) : devices.isError ? (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void devices.refetch()}>
              Retry
            </Button>
          }
        >
          Could not load the devices: {devices.error.message}
        </Alert>
      ) : areas.length === 0 ? (
        <Alert severity="info">No devices match.</Alert>
      ) : (
        <Stack spacing={4}>
          {areas.map(([area, list]) => (
            <Box component="section" key={area} aria-label={area}>
              <Typography variant="overline" component="h2" color="text.secondary">
                {area}
              </Typography>
              <Grid container spacing={2}>
                {list.map(device => (
                  <Grid key={device.id} size={{ xs: 12, sm: 6, lg: 4, xl: 3 }}>
                    <DeviceCard device={device} onOpen={setSelected} />
                  </Grid>
                ))}
              </Grid>
            </Box>
          ))}
        </Stack>
      )}

      <DeviceDetailsPanel device={selected} onClose={() => setSelected(null)} />
    </>
  )
}
