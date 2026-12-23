import DownloadIcon from '@mui/icons-material/FileDownloadOutlined'
import UploadIcon from '@mui/icons-material/FileUploadOutlined'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import FormLabel from '@mui/material/FormLabel'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { exportSettings, importSettings, readSettingsFile, type SettingsFile } from '../api/settingsTransfer'

const plural = (count: number, one: string) => `${count} ${one}${count === 1 ? '' : 's'}`

/** Saves the browser a file under a name of our choosing. */
function download(file: SettingsFile) {
  const url = URL.createObjectURL(new Blob([JSON.stringify(file, null, 2)], { type: 'application/json' }))
  const link = document.createElement('a')
  link.href = url
  link.download = `homelab-settings-${file.exportedAt.slice(0, 10)}.json`
  link.click()
  URL.revokeObjectURL(url)
}

interface ConfigurationTransferProps {
  /** Whether the account may import (administrators); otherwise only export is offered. */
  canImport: boolean
}

/**
 * Export and import of the whole configuration, to copy it between machines: export downloads a JSON file, import
 * reads one, says what it holds, and replaces the configuration only once confirmed.
 */
export function ConfigurationTransfer({ canImport }: ConfigurationTransferProps) {
  const queryClient = useQueryClient()
  const input = useRef<HTMLInputElement>(null)
  const [picked, setPicked] = useState<SettingsFile | null>(null)
  const [pickError, setPickError] = useState<string | null>(null)

  const exporting = useMutation({ mutationFn: exportSettings, onSuccess: download })
  const importing = useMutation({
    mutationFn: importSettings,
    onSuccess: () => {
      setPicked(null)
      // Everything on screen may have changed.
      return queryClient.invalidateQueries()
    },
  })

  const pick = async (file: File | undefined) => {
    if (input.current) input.current.value = ''
    if (!file) return
    importing.reset()
    try {
      setPicked(await readSettingsFile(file))
      setPickError(null)
    } catch (e) {
      setPicked(null)
      setPickError((e as Error).message)
    }
  }

  const result = importing.data
  const error = pickError ?? exporting.error?.message ?? importing.error?.message

  return (
    <Box>
      <FormLabel component="div">Configuration</FormLabel>
      <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5, mb: 1.5 }}>
        Copy the heating, zones, programs, holidays, sensors and boiler to another machine.
      </Typography>
      <Stack direction="row" spacing={1}>
        <Button
          variant="outlined"
          startIcon={<DownloadIcon />}
          loading={exporting.isPending}
          onClick={() => exporting.mutate()}
        >
          Export
        </Button>
        {canImport && (
          <>
            <Button variant="outlined" startIcon={<UploadIcon />} onClick={() => input.current?.click()}>
              Import
            </Button>
            <input
              ref={input}
              type="file"
              accept="application/json,.json"
              hidden
              data-testid="settings-file"
              onChange={e => pick(e.target.files?.[0])}
            />
          </>
        )}
      </Stack>

      {error && (
        <Alert severity="error" sx={{ mt: 2 }}>
          {error}
        </Alert>
      )}

      {picked && (
        <Alert
          severity="warning"
          sx={{ mt: 2 }}
          action={
            <Stack spacing={0.5}>
              <Button color="inherit" size="small" loading={importing.isPending} onClick={() => importing.mutate(picked)}>
                Replace
              </Button>
              <Button color="inherit" size="small" disabled={importing.isPending} onClick={() => setPicked(null)}>
                Cancel
              </Button>
            </Stack>
          }
        >
          <strong>Exported {new Date(picked.exportedAt).toLocaleString()}</strong>: {plural(picked.zones.length, 'zone')}
          , {plural(picked.holidays.length, 'holiday')}.
          <br />
          This replaces every zone, program and holiday here, and ends running holds and boosts. Heating stays on or off
          as it is.
        </Alert>
      )}

      {result && (
        <Alert severity={result.warnings.length > 0 ? 'warning' : 'success'} sx={{ mt: 2 }}>
          Imported {plural(result.zones, 'zone')} and {plural(result.holidays, 'holiday')}.
          {result.warnings.length > 0 && (
            <Box component="ul" sx={{ m: 0, mt: 0.5, pl: 2 }}>
              {result.warnings.map(w => (
                <li key={w}>{w}</li>
              ))}
            </Box>
          )}
        </Alert>
      )}
    </Box>
  )
}
