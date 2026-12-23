import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import InputAdornment from '@mui/material/InputAdornment'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import type { Actuator } from '../../api/actuators'
import { heatingLevels, type HeatingLevel, type Zone, type ZoneDefinition } from '../../api/heating'
import type { Sensor } from '../../api/sensors'
import { SidePanel } from '../../components/SidePanel'
import { DeleteButton } from './DeleteButton'

interface ZonePanelProps {
  /** The zone to edit, 'new' to add one, or null when closed. */
  zone: Zone | 'new' | null
  sensors: Sensor[]
  actuators: Actuator[]
  /** The boiler's actuator from the settings; null for the one whose kind is Boiler. It cannot be a valve. */
  boilerId: string | null
  /** The shared temperature of each level. */
  levels: Record<HeatingLevel, number>
  busy: boolean
  error: string | null
  onClose: () => void
  onSave: (zone: ZoneDefinition, id: number | null) => void
  onDelete: (zone: Zone) => void
}

/** Adds or changes a zone in the side panel: name, minimum, sensors, valves, and level temperatures of its own. */
export function ZonePanel({ zone, ...props }: ZonePanelProps) {
  return (
    <SidePanel
      open={zone !== null}
      onClose={props.onClose}
      title={zone === 'new' ? 'Add zone' : zone ? zone.name : 'Zone'}
      subtitle="A part of the home heated to one target."
      width={480}
    >
      {zone && <ZoneForm key={zone === 'new' ? 'new' : zone.id} zone={zone === 'new' ? null : zone} {...props} />}
    </SidePanel>
  )
}

const inRange = (value: string) => value !== '' && Number(value) >= 5 && Number(value) <= 30

function ZoneForm({
  zone,
  sensors,
  actuators,
  boilerId,
  levels,
  busy,
  error,
  onClose,
  onSave,
  onDelete,
}: Omit<ZonePanelProps, 'zone'> & { zone: Zone | null }) {
  const [name, setName] = useState(zone?.name ?? '')
  const [minimum, setMinimum] = useState(String(zone?.minimumTemperature ?? 16))
  const [sensorIds, setSensorIds] = useState<string[]>(zone?.sensorIds ?? [])
  const [valveIds, setValveIds] = useState<string[]>(zone?.valveIds ?? [])
  const [own, setOwn] = useState<Partial<Record<HeatingLevel, string>>>(() =>
    Object.fromEntries(Object.entries(zone?.levelTemperatures ?? {}).map(([level, t]) => [level, String(t)])),
  )

  const ownFilled = Object.entries(own).filter(([, value]) => value !== undefined && value !== '')
  const valid = name.trim() !== '' && inRange(minimum) && ownFilled.every(([, value]) => inRange(value!))
  const nameOf = (id: string) => sensors.find(s => s.id === id)?.name ?? id
  const valveNameOf = (id: string) => actuators.find(a => a.id === id)?.name ?? id

  // Every switch but the boiler can be a valve; the ones marked as valves come first.
  const isBoiler = (a: Actuator) => (boilerId === null ? a.kind === 'Boiler' : a.id === boilerId)
  const valveChoices = actuators
    .filter(a => !isBoiler(a))
    .sort((a, b) => Number(b.kind === 'Valve') - Number(a.kind === 'Valve') || a.name.localeCompare(b.name))

  return (
    <Stack
      component="form"
      spacing={2.5}
      onSubmit={e => {
        e.preventDefault()
        if (!valid) return
        onSave(
          {
            name: name.trim(),
            minimumTemperature: Number(minimum),
            sensorIds,
            levelTemperatures: Object.fromEntries(ownFilled.map(([level, value]) => [level, Number(value)])),
            valveIds,
          },
          zone?.id ?? null,
        )
      }}
    >
      <TextField label="Name" value={name} onChange={e => setName(e.target.value)} required autoFocus={zone === null} />
      <TextField
        label="Minimum temperature"
        type="number"
        value={minimum}
        onChange={e => setMinimum(e.target.value)}
        error={!inRange(minimum)}
        helperText="Below this the zone starts the boiler, whatever the schedule says. 5–30 °C."
        slotProps={{
          htmlInput: { step: 0.5, min: 5, max: 30 },
          input: { endAdornment: <InputAdornment position="end">°C</InputAdornment> },
        }}
      />
      <TextField
        select
        label="Sensors"
        value={sensorIds}
        onChange={e => setSensorIds(e.target.value as unknown as string[])}
        helperText="The zone's temperature is their average."
        slotProps={{
          select: {
            multiple: true,
            renderValue: selected => (
              <Stack direction="row" spacing={0.5} useFlexGap sx={{ flexWrap: 'wrap' }}>
                {(selected as string[]).map(id => (
                  <Chip key={id} size="small" label={nameOf(id)} />
                ))}
              </Stack>
            ),
          },
        }}
      >
        {sensors.map(s => (
          <MenuItem key={s.id} value={s.id}>
            {s.name}
            {s.area && (
              <Typography component="span" variant="body2" color="text.secondary" sx={{ ml: 1 }}>
                {s.area}
              </Typography>
            )}
          </MenuItem>
        ))}
      </TextField>
      <TextField
        select
        label="Valves"
        value={valveIds}
        onChange={e => setValveIds(e.target.value as unknown as string[])}
        helperText="Open while the zone asks for heat, closed otherwise. Zones may share a valve."
        slotProps={{
          select: {
            multiple: true,
            renderValue: selected => (
              <Stack direction="row" spacing={0.5} useFlexGap sx={{ flexWrap: 'wrap' }}>
                {(selected as string[]).map(id => (
                  <Chip key={id} size="small" label={valveNameOf(id)} />
                ))}
              </Stack>
            ),
          },
        }}
      >
        {valveChoices.length === 0 && (
          <MenuItem disabled value="">
            No switches: run a discovery on the Actuators page.
          </MenuItem>
        )}
        {valveChoices.map(a => (
          <MenuItem key={a.id} value={a.id}>
            {a.name}
            <Typography component="span" variant="body2" color="text.secondary" sx={{ ml: 1 }}>
              {[a.kind === 'Valve' ? 'Valve' : null, a.area, a.missing ? 'missing' : null].filter(Boolean).join(' · ')}
            </Typography>
          </MenuItem>
        ))}
      </TextField>

      <div>
        <Typography variant="subtitle2">Level temperatures of its own</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 1.5 }}>
          Leave empty to use the shared temperature.
        </Typography>
        <Stack direction="row" spacing={1.5} useFlexGap sx={{ flexWrap: 'wrap' }}>
          {heatingLevels.map(level => (
            <TextField
              key={level}
              size="small"
              type="number"
              label={level}
              placeholder={String(levels[level])}
              value={own[level] ?? ''}
              onChange={e => setOwn(o => ({ ...o, [level]: e.target.value }))}
              error={own[level] !== undefined && own[level] !== '' && !inRange(own[level]!)}
              slotProps={{ htmlInput: { step: 0.5, min: 5, max: 30 }, inputLabel: { shrink: true } }}
              sx={{ width: 100 }}
            />
          ))}
        </Stack>
      </div>

      {error && <Alert severity="error">{error}</Alert>}

      <Stack direction="row" spacing={1}>
        <Button type="submit" variant="contained" disabled={!valid} loading={busy}>
          {zone ? 'Save zone' : 'Add zone'}
        </Button>
        <Button onClick={onClose}>Cancel</Button>
        {zone && <DeleteButton what="zone" busy={busy} onDelete={() => onDelete(zone)} />}
      </Stack>
    </Stack>
  )
}
