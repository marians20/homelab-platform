import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Grid from '@mui/material/Grid'
import Snackbar from '@mui/material/Snackbar'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import {
  boostZone,
  clearZoneOverride,
  getHeatingSettings,
  getHeatingTargets,
  getHeatingZones,
  heatingQueryKey,
  heatingSettingsQueryKey,
  heatingStatusQuery,
  heatingTargetsQueryKey,
  heatingZonesQueryKey,
  holdZone,
  setHeatingEnabled,
  type Zone,
} from '../../api/heating'
import { useAuth } from '../../auth/useAuth'
import { Loader } from '../../components/Loader'
import { useNow } from '../../utils/useNow'
import { BoilerCard } from './BoilerCard'
import { HoldPanel } from './HoldPanel'
import { ZoneCard } from './ZoneCard'

type ZoneChange = { zone: Zone } & ({ hold: { temperature: number; until: Date } } | { boost: number } | { cancel: true })

const refetchInterval = 30_000

/**
 * The heating: the boiler and why it is on or off, the switch that turns heating on or off, and a card per zone
 * with its temperature, target, and hold / boost. The controller runs every minute, so this refreshes every 30 s.
 */
export function HeatingPage() {
  const queryClient = useQueryClient()
  const now = useNow(30_000)
  const status = useQuery(heatingStatusQuery)
  const settings = useQuery({ queryKey: heatingSettingsQueryKey, queryFn: getHeatingSettings })
  const zones = useQuery({ queryKey: heatingZonesQueryKey, queryFn: getHeatingZones, refetchInterval })
  const targets = useQuery({ queryKey: heatingTargetsQueryKey, queryFn: getHeatingTargets, refetchInterval })
  const [holding, setHolding] = useState<Zone | null>(null)
  const [error, setError] = useState<string | null>(null)
  // Guests only look.
  const readOnly = !useAuth().canOperate

  const refresh = () => queryClient.invalidateQueries({ queryKey: heatingQueryKey })

  const toggle = useMutation({
    mutationFn: setHeatingEnabled,
    onSuccess: saved => {
      queryClient.setQueryData(heatingSettingsQueryKey, saved)
      void refresh()
    },
    onError: e => setError(e.message),
  })

  const change = useMutation({
    mutationFn: (c: ZoneChange) =>
      'hold' in c
        ? holdZone(c.zone.id, c.hold.temperature, c.hold.until.toISOString())
        : 'boost' in c
          ? boostZone(c.zone.id, c.boost)
          : clearZoneOverride(c.zone.id),
    onSuccess: () => {
      setHolding(null)
      void refresh()
    },
    onError: e => setError(e.message),
  })

  const queries = [status, settings, zones, targets]
  const failed = queries.find(q => q.isError)
  const holdTarget = targets.data?.find(t => t.zoneId === holding?.id)?.target

  return (
    <>
      <Typography variant="h5" component="h1" sx={{ mb: 3 }}>
        Heating
      </Typography>

      {failed ? (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void refresh()}>
              Retry
            </Button>
          }
        >
          Could not load the heating: {failed.error?.message}
        </Alert>
      ) : queries.some(q => q.isPending) ? (
        <Loader label="Reading the heating…" />
      ) : (
        <Stack spacing={4}>
          <BoilerCard
            status={status.data!}
            enabled={settings.data!.enabled}
            busy={toggle.isPending}
            readOnly={readOnly}
            onEnabledChange={enabled => toggle.mutate(enabled)}
            now={now}
          />

          <Box component="section" aria-label="Zones">
            <Typography variant="overline" component="h2" color="text.secondary">
              Zones
            </Typography>
            {zones.data!.length === 0 ? (
              <Alert severity="info">No zones yet. Add them through the Api (POST /api/v1/heating/zones).</Alert>
            ) : (
              <Grid container spacing={2}>
                {zones.data!.map(zone => (
                  <Grid key={zone.id} size={{ xs: 12, sm: 6, lg: 4, xl: 3 }}>
                    <ZoneCard
                      zone={zone}
                      status={status.data!.zones.find(z => z.zoneId === zone.id)}
                      target={targets.data!.find(t => t.zoneId === zone.id)?.target}
                      busy={change.isPending && change.variables.zone.id === zone.id}
                      readOnly={readOnly}
                      onHold={setHolding}
                      onBoost={(z, minutes) => change.mutate({ zone: z, boost: minutes })}
                      onCancel={z => change.mutate({ zone: z, cancel: true })}
                      now={now}
                    />
                  </Grid>
                ))}
              </Grid>
            )}
          </Box>
        </Stack>
      )}

      <HoldPanel
        zone={holding}
        initialTemperature={holdTarget?.temperature ?? 21}
        initialUntil={holdTarget?.until ? new Date(holdTarget.until) : new Date(now + 2 * 3_600_000)}
        busy={change.isPending}
        now={now}
        onClose={() => setHolding(null)}
        onHold={(zone, temperature, until) => change.mutate({ zone, hold: { temperature, until } })}
      />

      <Snackbar
        open={error !== null}
        autoHideDuration={6000}
        onClose={() => setError(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert severity="error" variant="filled" onClose={() => setError(null)}>
          {error}
        </Alert>
      </Snackbar>
    </>
  )
}
