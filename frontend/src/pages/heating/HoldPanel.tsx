import Button from '@mui/material/Button'
import Slider from '@mui/material/Slider'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import type { Zone } from '../../api/heating'
import { SidePanel } from '../../components/SidePanel'
import { celsius } from './format'

interface HoldPanelProps {
  /** The zone to hold; the panel is closed when null. */
  zone: Zone | null
  /** The temperature to start from, usually the zone's target. */
  initialTemperature: number
  /** The end to start from, usually the next program change. */
  initialUntil: Date
  busy: boolean
  /** The current time; the end must be after it. */
  now: number
  onClose: () => void
  onHold: (zone: Zone, temperature: number, until: Date) => void
}

/** "2026-12-09T23:00" in local time, for a datetime-local input. */
const toInputValue = (date: Date) => {
  const local = new Date(date.getTime() - date.getTimezoneOffset() * 60_000)
  return local.toISOString().slice(0, 16)
}

/** Holds a zone at a temperature until a time, in the side panel. */
export function HoldPanel({ zone, initialTemperature, initialUntil, busy, now, onClose, onHold }: HoldPanelProps) {
  return (
    <SidePanel
      open={zone !== null}
      onClose={onClose}
      title={zone ? `Hold ${zone.name}` : 'Hold'}
      subtitle="Overrides the schedule until the time you set."
    >
      {zone && (
        <HoldForm
          key={zone.id}
          zone={zone}
          initialTemperature={initialTemperature}
          initialUntil={initialUntil}
          busy={busy}
          now={now}
          onClose={onClose}
          onHold={onHold}
        />
      )}
    </SidePanel>
  )
}

function HoldForm({ zone, initialTemperature, initialUntil, busy, now, onClose, onHold }: Omit<HoldPanelProps, 'zone'> & { zone: Zone }) {
  const [temperature, setTemperature] = useState(Math.min(30, Math.max(5, Math.round(initialTemperature * 2) / 2)))
  const [until, setUntil] = useState(toInputValue(initialUntil))
  const end = new Date(until)
  const valid = until !== '' && !Number.isNaN(end.getTime()) && end.getTime() > now

  return (
    <Stack
      component="form"
      spacing={3}
      onSubmit={e => {
        e.preventDefault()
        if (valid) onHold(zone, temperature, end)
      }}
    >
      <div>
        <Typography id="hold-temperature" gutterBottom>
          Temperature: <strong>{celsius(temperature)}</strong>
        </Typography>
        <Slider
          aria-labelledby="hold-temperature"
          value={temperature}
          min={5}
          max={30}
          step={0.5}
          marks={[
            { value: 5, label: '5 °C' },
            { value: 18, label: '18' },
            { value: 21, label: '21' },
            { value: 30, label: '30 °C' },
          ]}
          valueLabelDisplay="auto"
          onChange={(_, value) => setTemperature(value as number)}
        />
      </div>
      <TextField
        label="Until"
        type="datetime-local"
        value={until}
        onChange={e => setUntil(e.target.value)}
        error={!valid}
        helperText={valid ? 'The schedule takes over again then.' : 'Pick a time in the future.'}
        slotProps={{ inputLabel: { shrink: true } }}
      />
      <Stack direction="row" spacing={1}>
        <Button type="submit" variant="contained" disabled={!valid} loading={busy}>
          Hold
        </Button>
        <Button onClick={onClose}>Cancel</Button>
      </Stack>
    </Stack>
  )
}
