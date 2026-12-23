import DarkModeIcon from '@mui/icons-material/DarkModeOutlined'
import LightModeIcon from '@mui/icons-material/LightModeOutlined'
import SettingsBrightnessIcon from '@mui/icons-material/SettingsBrightnessOutlined'
import Button from '@mui/material/Button'
import Divider from '@mui/material/Divider'
import FormLabel from '@mui/material/FormLabel'
import { useColorScheme } from '@mui/material/styles'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Typography from '@mui/material/Typography'
import { useAuth } from '../auth/useAuth'
import { SidePanel } from '../components/SidePanel'
import { ConfigurationTransfer } from './ConfigurationTransfer'

type Mode = 'light' | 'dark' | 'system'

interface SettingsPanelProps {
  open: boolean
  onClose: () => void
}

/**
 * User settings: the theme, saved in this browser, and the configuration's export (not for guests) and import
 * (administrators only).
 */
export function SettingsPanel({ open, onClose }: SettingsPanelProps) {
  const { mode, setMode } = useColorScheme()
  const { canOperate, isAdmin } = useAuth()

  return (
    <SidePanel
      open={open}
      onClose={onClose}
      title="Settings"
      actions={<Button onClick={onClose}>Close</Button>}
    >
      <FormLabel id="theme-label">Theme</FormLabel>
      <ToggleButtonGroup
        aria-labelledby="theme-label"
        value={mode ?? 'system'}
        exclusive
        fullWidth
        size="small"
        onChange={(_, value: Mode | null) => value && setMode(value)}
        sx={{ mt: 1 }}
      >
        <ToggleButton value="light">
          <LightModeIcon fontSize="small" sx={{ mr: 1 }} />
          Light
        </ToggleButton>
        <ToggleButton value="dark">
          <DarkModeIcon fontSize="small" sx={{ mr: 1 }} />
          Dark
        </ToggleButton>
        <ToggleButton value="system">
          <SettingsBrightnessIcon fontSize="small" sx={{ mr: 1 }} />
          Auto
        </ToggleButton>
      </ToggleButtonGroup>
      <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
        Auto follows the light or dark setting of your device. Saved in this browser.
      </Typography>
      {canOperate && (
        <>
          <Divider sx={{ my: 3 }} />
          <ConfigurationTransfer canImport={isAdmin} />
        </>
      )}
    </SidePanel>
  )
}
