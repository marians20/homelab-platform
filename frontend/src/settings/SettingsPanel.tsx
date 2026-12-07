import DarkModeIcon from '@mui/icons-material/DarkModeOutlined'
import LightModeIcon from '@mui/icons-material/LightModeOutlined'
import SettingsBrightnessIcon from '@mui/icons-material/SettingsBrightnessOutlined'
import Button from '@mui/material/Button'
import FormLabel from '@mui/material/FormLabel'
import { useColorScheme } from '@mui/material/styles'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Typography from '@mui/material/Typography'
import { SidePanel } from '../components/SidePanel'

type Mode = 'light' | 'dark' | 'system'

interface SettingsPanelProps {
  open: boolean
  onClose: () => void
}

/** User settings. The choices are saved in the browser and apply at once. */
export function SettingsPanel({ open, onClose }: SettingsPanelProps) {
  const { mode, setMode } = useColorScheme()

  return (
    <SidePanel
      open={open}
      onClose={onClose}
      title="Settings"
      subtitle="Saved in this browser"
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
        Auto follows the light or dark setting of your device.
      </Typography>
    </SidePanel>
  )
}
