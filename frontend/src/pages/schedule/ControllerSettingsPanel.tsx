import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import InputAdornment from '@mui/material/InputAdornment'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import { useState } from 'react'
import type { Actuator } from '../../api/actuators'
import type { HeatingSettings } from '../../api/heating'
import { SidePanel } from '../../components/SidePanel'

interface ControllerSettingsPanelProps {
  open: boolean
  settings: HeatingSettings
  actuators: Actuator[]
  busy: boolean
  error: string | null
  onClose: () => void
  onSave: (settings: HeatingSettings) => void
}

type NumberField = Exclude<keyof HeatingSettings, 'enabled' | 'boilerActuatorId' | 'timeZone'>

/** The controller's numbers, with the Api's limits. */
const fields: { key: NumberField; label: string; unit: string; min: number; max: number; step: number; help: string }[] = [
  { key: 'turnOnBelow', label: 'Start below target by', unit: '°C', min: 0.1, max: 2, step: 0.1, help: 'A leading zone starts the boiler this far below its target.' },
  { key: 'turnOffAbove', label: 'Stop above target by', unit: '°C', min: 0, max: 2, step: 0.1, help: 'It keeps asking for heat until this far above.' },
  { key: 'guardMargin', label: 'Minimum margin', unit: '°C', min: 0.1, max: 3, step: 0.1, help: 'A zone below its minimum asks for heat until this far above it.' },
  { key: 'leadCeiling', label: 'Lead ceiling', unit: '°C', min: 0.5, max: 5, step: 0.1, help: 'A cold zone is not heated once a leading zone is this far above its target. Also where a boost stops.' },
  { key: 'frostFloor', label: 'Frost floor', unit: '°C', min: 0, max: 15, step: 0.5, help: 'While heating is off, every zone is kept above this.' },
  { key: 'minimumOnMinutes', label: 'Minimum on time', unit: 'min', min: 1, max: 60, step: 1, help: 'Once started, the boiler runs at least this long.' },
  { key: 'minimumOffMinutes', label: 'Minimum off time', unit: 'min', min: 1, max: 60, step: 1, help: 'Once stopped, it rests at least this long.' },
  { key: 'maximumRunMinutes', label: 'Maximum run', unit: 'min', min: 30, max: 720, step: 10, help: 'The longest it runs without a break.' },
  { key: 'staleAfterMinutes', label: 'Ignore readings older than', unit: 'min', min: 5, max: 1440, step: 5, help: 'The thermometers report only when the value changes, up to about 3 h apart.' },
]

/** The controller's settings in the side panel: boiler, time zone, margins and times. */
export function ControllerSettingsPanel({ open, ...props }: ControllerSettingsPanelProps) {
  return (
    <SidePanel open={open} onClose={props.onClose} title="Controller settings" subtitle="How the heating drives the boiler." width={480}>
      {open && <SettingsForm {...props} />}
    </SidePanel>
  )
}

function SettingsForm({ settings, actuators, busy, error, onClose, onSave }: Omit<ControllerSettingsPanelProps, 'open'>) {
  const [values, setValues] = useState<Record<NumberField, string>>(
    () => Object.fromEntries(fields.map(f => [f.key, String(settings[f.key])])) as Record<NumberField, string>,
  )
  const [boiler, setBoiler] = useState(settings.boilerActuatorId ?? '')
  const [timeZone, setTimeZone] = useState(settings.timeZone)

  const outOfRange = (f: (typeof fields)[number]) =>
    values[f.key] === '' || Number(values[f.key]) < f.min || Number(values[f.key]) > f.max
  const valid = timeZone.trim() !== '' && fields.every(f => !outOfRange(f))

  return (
    <Stack
      component="form"
      spacing={2.5}
      onSubmit={e => {
        e.preventDefault()
        if (!valid) return
        onSave({
          ...settings,
          ...Object.fromEntries(fields.map(f => [f.key, Number(values[f.key])])),
          boilerActuatorId: boiler === '' ? null : boiler,
          timeZone: timeZone.trim(),
        })
      }}
    >
      <TextField
        select
        label="Boiler"
        value={boiler}
        onChange={e => setBoiler(e.target.value)}
        slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
      >
        <MenuItem value="">The actuator whose kind is Boiler</MenuItem>
        {actuators.map(a => (
          <MenuItem key={a.id} value={a.id}>
            {a.name} ({a.entityId})
          </MenuItem>
        ))}
      </TextField>
      <TextField
        label="Time zone"
        value={timeZone}
        onChange={e => setTimeZone(e.target.value)}
        helperText="The programs' times are in this zone, e.g. Europe/Bucharest."
      />
      {fields.map(f => (
        <TextField
          key={f.key}
          type="number"
          label={f.label}
          value={values[f.key]}
          onChange={e => setValues(v => ({ ...v, [f.key]: e.target.value }))}
          error={outOfRange(f)}
          helperText={outOfRange(f) ? `${f.min}–${f.max} ${f.unit}` : f.help}
          slotProps={{
            htmlInput: { step: f.step, min: f.min, max: f.max },
            input: { endAdornment: <InputAdornment position="end">{f.unit}</InputAdornment> },
          }}
        />
      ))}

      {error && <Alert severity="error">{error}</Alert>}

      <Stack direction="row" spacing={1}>
        <Button type="submit" variant="contained" disabled={!valid} loading={busy}>
          Save settings
        </Button>
        <Button onClick={onClose}>Cancel</Button>
      </Stack>
    </Stack>
  )
}
