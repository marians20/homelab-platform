import RadarIcon from '@mui/icons-material/RadarOutlined'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Grid from '@mui/material/Grid'
import Snackbar from '@mui/material/Snackbar'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import {
  actuatorsQueryKey,
  discoverActuators,
  getActuators,
  replaceActuator,
  setActuatorKind,
  setActuatorState,
  type Actuator,
  type ActuatorKind,
} from '../../api/actuators'
import { getHeatingSettings, heatingSettingsQueryKey } from '../../api/heating'
import { Loader } from '../../components/Loader'
import { groupByArea } from '../../utils/groupByArea'
import { ActuatorCard } from './ActuatorCard'

type Change = { id: string } & ({ on: boolean } | { kind: ActuatorKind | null })

/**
 * The execution elements: every Home Assistant switch, with its state and an on/off switch. Mark the boiler relay
 * with Kind = Boiler. While heating is on, the boiler's switch belongs to the heating controller and is locked here.
 * States are refreshed every 30 seconds, since they can change outside this app.
 */
export function ActuatorsPage() {
  const queryClient = useQueryClient()
  const actuators = useQuery({ queryKey: actuatorsQueryKey, queryFn: getActuators, refetchInterval: 30_000 })
  const heating = useQuery({ queryKey: heatingSettingsQueryKey, queryFn: getHeatingSettings })
  const [message, setMessage] = useState<{ severity: 'success' | 'error'; text: string } | null>(null)

  const change = useMutation({
    mutationFn: (c: Change) => ('on' in c ? setActuatorState(c.id, c.on) : setActuatorKind(c.id, c.kind)),
    onSuccess: actuator => queryClient.setQueryData<Actuator[]>(actuatorsQueryKey, list => replaceActuator(list, actuator)),
    onError: error => setMessage({ severity: 'error', text: error.message }),
  })

  const discover = useMutation({
    mutationFn: discoverActuators,
    onSuccess: ({ added, updated, missing, total }) => {
      setMessage({
        severity: 'success',
        text: `Discovery done: ${added} added, ${updated} updated, ${missing} missing, ${total} actuators.`,
      })
      void queryClient.invalidateQueries({ queryKey: actuatorsQueryKey })
    },
    onError: error => setMessage({ severity: 'error', text: `Discovery failed: ${error.message}` }),
  })

  // Boilers first, then every area.
  const sections = useMemo(() => {
    const list = actuators.data ?? []
    const boilers = list.filter(a => a.kind === 'Boiler')
    const rest = groupByArea(list.filter(a => a.kind !== 'Boiler'))
    return boilers.length > 0 ? ([['Heating', boilers], ...rest] as [string, Actuator[]][]) : rest
  }, [actuators.data])

  const busyId = change.isPending ? change.variables.id : null

  // While heating is on, the controller owns the boiler and would set a hand-switched relay back within a minute.
  const heatingOn = heating.data?.enabled === true
  const boilerId = heating.data?.boilerActuatorId ?? null
  const isHeatingBoiler = (a: Actuator) => heatingOn && (boilerId === null ? a.kind === 'Boiler' : a.id === boilerId)

  return (
    <>
      <Stack direction="row" spacing={2} useFlexGap sx={{ alignItems: 'center', mb: 3, flexWrap: 'wrap' }}>
        <Typography variant="h5" component="h1" sx={{ flexGrow: 1 }}>
          Actuators
        </Typography>
        <Button variant="contained" startIcon={<RadarIcon />} loading={discover.isPending} onClick={() => discover.mutate()}>
          Discover switches
        </Button>
      </Stack>

      {actuators.isPending ? (
        <Loader label="Reading the switches…" />
      ) : actuators.isError ? (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void actuators.refetch()}>
              Retry
            </Button>
          }
        >
          Could not load the actuators: {actuators.error.message}
        </Alert>
      ) : sections.length === 0 ? (
        <Alert severity="info">No actuators yet. Run a discovery to find the switches in Home Assistant.</Alert>
      ) : (
        <Stack spacing={4}>
          {sections.map(([title, list]) => (
            <Box component="section" key={title} aria-label={title}>
              <Typography variant="overline" component="h2" color="text.secondary">
                {title}
              </Typography>
              <Grid container spacing={2}>
                {list.map(actuator => (
                  <Grid key={actuator.id} size={{ xs: 12, sm: 6, lg: 4, xl: 3 }}>
                    <ActuatorCard
                      actuator={actuator}
                      busy={busyId === actuator.id}
                      controlledByHeating={isHeatingBoiler(actuator)}
                      onSwitch={(a, on) => change.mutate({ id: a.id, on })}
                      onKindChange={(a, kind) => change.mutate({ id: a.id, kind })}
                    />
                  </Grid>
                ))}
              </Grid>
            </Box>
          ))}
        </Stack>
      )}

      <Snackbar
        open={message !== null}
        autoHideDuration={6000}
        onClose={() => setMessage(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert severity={message?.severity ?? 'success'} variant="filled" onClose={() => setMessage(null)}>
          {message?.text}
        </Alert>
      </Snackbar>
    </>
  )
}
