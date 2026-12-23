import AddIcon from '@mui/icons-material/Add'
import EditCalendarIcon from '@mui/icons-material/EditCalendarOutlined'
import EditIcon from '@mui/icons-material/EditOutlined'
import TuneIcon from '@mui/icons-material/Tune'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Paper from '@mui/material/Paper'
import Snackbar from '@mui/material/Snackbar'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { actuatorsQueryKey, getActuators } from '../../api/actuators'
import {
  createHoliday,
  createZone,
  deleteHoliday,
  deleteZone,
  getHeatingHolidays,
  getHeatingLevels,
  getHeatingSettings,
  getHeatingZones,
  heatingHolidaysQueryKey,
  heatingLevelsQueryKey,
  heatingQueryKey,
  heatingSettingsQueryKey,
  heatingZonesQueryKey,
  setHeatingLevels,
  setZoneProgram,
  updateHeatingSettings,
  updateHoliday,
  updateZone,
  type HeatingLevel,
  type Holiday,
  type Zone,
} from '../../api/heating'
import { getSensors, sensorsQueryKey } from '../../api/sensors'
import { useAuth } from '../../auth/useAuth'
import { Loader } from '../../components/Loader'
import { useNow } from '../../utils/useNow'
import { celsius } from '../heating/format'
import { ControllerSettingsPanel } from './ControllerSettingsPanel'
import { HolidayPanel } from './HolidayPanel'
import { LevelsCard } from './LevelsCard'
import { levelPalettes } from './levelColors'
import { ProgramPanel } from './ProgramPanel'
import { LevelLegend, WeekTimeline } from './WeekTimeline'
import { ZonePanel } from './ZonePanel'

/** Which side panel is open, and on what. */
type Panel =
  | { kind: 'program'; zone: Zone }
  | { kind: 'zone'; zone: Zone | 'new' }
  | { kind: 'holiday'; holiday: Holiday | 'new' }
  | { kind: 'settings' }
  | null

/** A change to send, and what to say once it is done. */
interface Change {
  run: () => Promise<unknown>
  done: string
}

const period = (h: Holiday) => {
  const format = (iso: string) =>
    new Date(iso).toLocaleString(undefined, { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })
  return `${format(h.start)} → ${format(h.end)}`
}

/**
 * The heating's set-up: the level temperatures, each zone's week (edited in the side panel), the zones themselves,
 * holidays and away periods, and the controller's settings (administrators only).
 */
export function SchedulePage() {
  const queryClient = useQueryClient()
  const now = useNow(60_000)
  const [panel, setPanel] = useState<Panel>(null)
  const [message, setMessage] = useState<string | null>(null)
  // The controller's settings are for administrators only.
  const { isAdmin } = useAuth()

  const zones = useQuery({ queryKey: heatingZonesQueryKey, queryFn: getHeatingZones })
  const levels = useQuery({ queryKey: heatingLevelsQueryKey, queryFn: getHeatingLevels })
  const holidays = useQuery({ queryKey: heatingHolidaysQueryKey, queryFn: getHeatingHolidays })
  const settings = useQuery({ queryKey: heatingSettingsQueryKey, queryFn: getHeatingSettings })
  const sensors = useQuery({ queryKey: sensorsQueryKey, queryFn: getSensors, enabled: panel?.kind === 'zone' })
  const actuators = useQuery({
    queryKey: actuatorsQueryKey,
    queryFn: getActuators,
    enabled: panel?.kind === 'settings' || panel?.kind === 'zone',
  })

  const change = useMutation({
    mutationFn: (c: Change) => c.run(),
    onSuccess: (_, c) => {
      setPanel(null)
      setMessage(c.done)
      void queryClient.invalidateQueries({ queryKey: heatingQueryKey })
    },
  })
  const send = (c: Change) => change.mutate(c)
  const open = (p: Panel) => {
    change.reset()
    setPanel(p)
  }
  const error = change.error?.message ?? null

  const queries = [zones, levels, holidays, settings]
  const failed = queries.find(q => q.isError)
  const temperaturesOf = (zone: Zone) => ({ ...levels.data!, ...zone.levelTemperatures }) as Record<HeatingLevel, number>

  return (
    <>
      <Stack direction="row" spacing={1} useFlexGap sx={{ alignItems: 'center', mb: 3, flexWrap: 'wrap' }}>
        <Typography variant="h5" component="h1" sx={{ flexGrow: 1 }}>
          Schedule
        </Typography>
        {isAdmin && (
          <Button startIcon={<TuneIcon />} disabled={!settings.data} onClick={() => open({ kind: 'settings' })}>
            Controller settings
          </Button>
        )}
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => open({ kind: 'zone', zone: 'new' })}>
          Add zone
        </Button>
      </Stack>

      {failed ? (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void queryClient.invalidateQueries({ queryKey: heatingQueryKey })}>
              Retry
            </Button>
          }
        >
          Could not load the schedule: {failed.error?.message}
        </Alert>
      ) : queries.some(q => q.isPending) ? (
        <Loader label="Reading the schedule…" />
      ) : (
        <Stack spacing={4}>
          <LevelsCard
            key={JSON.stringify(levels.data)}
            levels={levels.data!}
            busy={change.isPending}
            onSave={l => send({ run: () => setHeatingLevels(l), done: 'Levels saved.' })}
          />

          <Box component="section" aria-label="Zones">
            <Typography variant="overline" component="h2" color="text.secondary">
              Zones
            </Typography>
            <LevelLegend temperatures={levels.data!} sx={{ mb: 1.5 }} />
            {zones.data!.length === 0 ? (
              <Alert severity="info">No zones yet. Add one for each room with a thermometer.</Alert>
            ) : (
              <Stack spacing={2}>
                {zones.data!.map(zone => (
                  <Card key={zone.id} component="article" aria-label={zone.name}>
                    <CardContent>
                      <Stack direction="row" spacing={1} useFlexGap sx={{ alignItems: 'center', mb: 2, flexWrap: 'wrap' }}>
                        <Typography variant="subtitle1" component="h3" sx={{ flexGrow: 1 }}>
                          {zone.name}
                        </Typography>
                        {Object.entries(zone.levelTemperatures).map(([level, t]) => (
                          <Chip
                            key={level}
                            size="small"
                            label={`${level} ${celsius(t)}`}
                            color={levelPalettes[level as HeatingLevel]}
                          />
                        ))}
                        <Chip size="small" variant="outlined" label={`Min ${celsius(zone.minimumTemperature)}`} />
                        <Chip
                          size="small"
                          variant="outlined"
                          color={zone.sensorIds.length === 0 ? 'error' : 'default'}
                          label={zone.sensorIds.length === 1 ? '1 sensor' : `${zone.sensorIds.length} sensors`}
                        />
                        <Button size="small" startIcon={<EditCalendarIcon />} onClick={() => open({ kind: 'program', zone })}>
                          Edit program
                        </Button>
                        <Button size="small" startIcon={<EditIcon />} onClick={() => open({ kind: 'zone', zone })}>
                          Edit zone
                        </Button>
                      </Stack>
                      {zone.program.length === 0 ? (
                        <Typography variant="body2" color="text.secondary">
                          No program: the zone sits at Frost ({celsius(temperaturesOf(zone).Frost)}) and does not lead. Only its
                          minimum starts the boiler.
                        </Typography>
                      ) : (
                        <WeekTimeline program={zone.program} temperatures={temperaturesOf(zone)} now={now} />
                      )}
                    </CardContent>
                  </Card>
                ))}
              </Stack>
            )}
          </Box>

          <Box component="section" aria-label="Holidays">
            <Stack direction="row" sx={{ alignItems: 'center' }}>
              <Typography variant="overline" component="h2" color="text.secondary" sx={{ flexGrow: 1 }}>
                Holidays and away
              </Typography>
              <Button size="small" startIcon={<AddIcon />} onClick={() => open({ kind: 'holiday', holiday: 'new' })}>
                Add holiday
              </Button>
            </Stack>
            {holidays.data!.length === 0 ? (
              <Typography color="text.secondary">None planned. A holiday holds a zone, or every zone, at one level.</Typography>
            ) : (
              <Stack spacing={1}>
                {holidays.data!.map(h => {
                  const running = new Date(h.start).getTime() <= now && now < new Date(h.end).getTime()
                  return (
                    <Paper key={h.id} variant="outlined" component="article" aria-label={h.name} sx={{ p: 1.5 }}>
                      <Stack direction="row" spacing={1.5} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
                        <Typography sx={{ fontWeight: 500 }}>{h.name}</Typography>
                        {running && <Chip size="small" color="primary" label="Now" />}
                        <Typography variant="body2" color="text.secondary" sx={{ flexGrow: 1 }}>
                          {period(h)}
                        </Typography>
                        <Chip size="small" label={h.level} color={levelPalettes[h.level]} />
                        <Chip
                          size="small"
                          variant="outlined"
                          label={h.zoneId === null ? 'Every zone' : (zones.data!.find(z => z.id === h.zoneId)?.name ?? `Zone ${h.zoneId}`)}
                        />
                        {h.priority !== 0 && <Chip size="small" variant="outlined" label={`Priority ${h.priority}`} />}
                        <Button size="small" startIcon={<EditIcon />} onClick={() => open({ kind: 'holiday', holiday: h })}>
                          Edit
                        </Button>
                      </Stack>
                    </Paper>
                  )
                })}
              </Stack>
            )}
          </Box>
        </Stack>
      )}

      {levels.data && (
        <>
          <ProgramPanel
            zone={panel?.kind === 'program' ? panel.zone : null}
            zones={zones.data ?? []}
            temperatures={panel?.kind === 'program' ? temperaturesOf(panel.zone) : levels.data}
            busy={change.isPending}
            error={error}
            onClose={() => setPanel(null)}
            onSave={(zone, program) =>
              send({ run: () => setZoneProgram(zone.id, program), done: `${zone.name}: program saved.` })
            }
          />
          <ZonePanel
            zone={panel?.kind === 'zone' ? panel.zone : null}
            sensors={sensors.data ?? []}
            actuators={actuators.data ?? []}
            boilerId={settings.data?.boilerActuatorId ?? null}
            levels={levels.data}
            busy={change.isPending}
            error={error}
            onClose={() => setPanel(null)}
            onSave={(zone, id) =>
              send(
                id === null
                  ? { run: () => createZone(zone), done: `${zone.name} added.` }
                  : { run: () => updateZone(id, zone), done: `${zone.name} saved.` },
              )
            }
            onDelete={zone => send({ run: () => deleteZone(zone.id), done: `${zone.name} deleted.` })}
          />
          <HolidayPanel
            holiday={panel?.kind === 'holiday' ? panel.holiday : null}
            zones={zones.data ?? []}
            levels={levels.data}
            busy={change.isPending}
            error={error}
            now={now}
            onClose={() => setPanel(null)}
            onSave={(holiday, id) =>
              send(
                id === null
                  ? { run: () => createHoliday(holiday), done: `${holiday.name} added.` }
                  : { run: () => updateHoliday(id, holiday), done: `${holiday.name} saved.` },
              )
            }
            onDelete={holiday => send({ run: () => deleteHoliday(holiday.id), done: `${holiday.name} deleted.` })}
          />
        </>
      )}
      {isAdmin && settings.data && (
        <ControllerSettingsPanel
          open={panel?.kind === 'settings'}
          settings={settings.data}
          actuators={actuators.data ?? []}
          busy={change.isPending}
          error={error}
          onClose={() => setPanel(null)}
          onSave={s => send({ run: () => updateHeatingSettings(s), done: 'Controller settings saved.' })}
        />
      )}

      {/* A failed level save has no panel to show its error in. */}
      <Snackbar
        open={message !== null || (panel === null && error !== null)}
        autoHideDuration={6000}
        onClose={() => {
          setMessage(null)
          change.reset()
        }}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert severity={message ? 'success' : 'error'} variant="filled">
          {message ?? error}
        </Alert>
      </Snackbar>
    </>
  )
}
