import AddIcon from '@mui/icons-material/Add'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Checkbox from '@mui/material/Checkbox'
import Divider from '@mui/material/Divider'
import FormControlLabel from '@mui/material/FormControlLabel'
import IconButton from '@mui/material/IconButton'
import MenuItem from '@mui/material/MenuItem'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import { heatingLevels, weekdays, type HeatingLevel, type SwitchPoint, type Weekday, type Zone } from '../../api/heating'
import { SidePanel } from '../../components/SidePanel'
import { WeekTimeline } from './WeekTimeline'
import { minutesOf, programProblem, timeOf } from './weekBlocks'

interface ProgramPanelProps {
  /** The zone whose program is edited; the panel is closed when null. */
  zone: Zone | null
  /** Every zone, to copy a program from. */
  zones: Zone[]
  temperatures: Record<HeatingLevel, number>
  busy: boolean
  /** Why the last save was refused, if it was. */
  error: string | null
  onClose: () => void
  onSave: (zone: Zone, program: SwitchPoint[]) => void
}

/** Edits a zone's weekly program in the side panel, with a live preview of the week. */
export function ProgramPanel({ zone, ...props }: ProgramPanelProps) {
  return (
    <SidePanel
      open={zone !== null}
      onClose={props.onClose}
      title={zone ? `${zone.name} program` : 'Program'}
      subtitle="Each point switches the zone to a level until its next point."
      width={640}
    >
      {zone && <ProgramForm key={zone.id} zone={zone} {...props} />}
    </SidePanel>
  )
}

const short = (time: string) => timeOf(minutesOf(time))

/** The points ordered by time, then by first day. */
const ordered = (points: SwitchPoint[]) =>
  [...points].sort(
    (a, b) => minutesOf(a.time) - minutesOf(b.time) || weekdays.indexOf(a.days[0]) - weekdays.indexOf(b.days[0]),
  )

function ProgramForm({ zone, zones, temperatures, busy, error, onClose, onSave }: Omit<ProgramPanelProps, 'zone'> & { zone: Zone }) {
  const [points, setPoints] = useState<SwitchPoint[]>(() => ordered(zone.program).map(p => ({ ...p, time: short(p.time) })))
  const problem = programProblem(points)
  const others = zones.filter(z => z.id !== zone.id && z.program.length > 0)

  const update = (index: number, change: Partial<SwitchPoint>) =>
    setPoints(list => list.map((p, i) => (i === index ? { ...p, ...change } : p)))

  return (
    <Stack spacing={2}>
      <WeekTimeline program={problem ? [] : points} temperatures={temperatures} legend />
      <Divider />

      {others.length > 0 && (
        <TextField
          select
          size="small"
          label="Copy the program of"
          value=""
          onChange={e => {
            const source = zones.find(z => z.id === Number(e.target.value))
            if (source) setPoints(ordered(source.program).map(p => ({ ...p, time: short(p.time) })))
          }}
        >
          {others.map(z => (
            <MenuItem key={z.id} value={z.id}>
              {z.name}
            </MenuItem>
          ))}
        </TextField>
      )}

      {points.length === 0 && (
        <Typography color="text.secondary">No points: the zone sits at Frost and does not lead.</Typography>
      )}

      {points.map((point, index) => (
        <Paper key={index} variant="outlined" sx={{ p: 1.5 }} component="fieldset" aria-label={`Point ${index + 1}`}>
          <Stack spacing={1.5}>
            <ToggleButtonGroup
              size="small"
              value={point.days}
              onChange={(_, days: Weekday[]) => update(index, { days: weekdays.filter(d => days.includes(d)) })}
              aria-label="Days"
              sx={{ flexWrap: 'wrap' }}
            >
              {weekdays.map(d => (
                <ToggleButton key={d} value={d} aria-label={d} sx={{ px: 1.25 }}>
                  {d.slice(0, 3)}
                </ToggleButton>
              ))}
            </ToggleButtonGroup>
            <Stack direction="row" spacing={1.5} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
              <TextField
                type="time"
                size="small"
                label="Time"
                value={point.time}
                onChange={e => update(index, { time: e.target.value })}
                slotProps={{ inputLabel: { shrink: true } }}
                sx={{ width: 130 }}
              />
              <TextField
                select
                size="small"
                label="Level"
                value={point.level}
                onChange={e => update(index, { level: e.target.value as HeatingLevel })}
                sx={{ width: 160 }}
              >
                {heatingLevels.map(level => (
                  <MenuItem key={level} value={level}>
                    {level} ({temperatures[level]} °C)
                  </MenuItem>
                ))}
              </TextField>
              <FormControlLabel
                label="Leads"
                control={<Checkbox checked={point.lead} onChange={(_, lead) => update(index, { lead })} />}
              />
              <IconButton
                aria-label={`Remove point ${index + 1}`}
                onClick={() => setPoints(list => list.filter((_, i) => i !== index))}
                sx={{ ml: 'auto' }}
              >
                <DeleteIcon />
              </IconButton>
            </Stack>
          </Stack>
        </Paper>
      ))}

      <Button
        startIcon={<AddIcon />}
        onClick={() => setPoints(list => [...list, { days: [...weekdays], time: '06:00', level: 'Comfort', lead: true }])}
        sx={{ alignSelf: 'flex-start' }}
      >
        Add point
      </Button>

      {(problem ?? error) && <Alert severity="error">{problem ?? error}</Alert>}

      <Stack direction="row" spacing={1}>
        <Button variant="contained" disabled={problem !== null} loading={busy} onClick={() => onSave(zone, points)}>
          Save program
        </Button>
        <Button onClick={onClose}>Cancel</Button>
      </Stack>
    </Stack>
  )
}
