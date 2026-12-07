import CloseIcon from '@mui/icons-material/Close'
import Box from '@mui/material/Box'
import Divider from '@mui/material/Divider'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'

interface SidePanelProps {
  open: boolean
  onClose: () => void
  title: string
  /** Smaller text under the title. */
  subtitle?: string
  /** Buttons pinned to the bottom of the panel. */
  actions?: ReactNode
  /** Panel width in pixels on larger screens. On phones the panel takes the whole width. */
  width?: number
  children: ReactNode
}

/**
 * A panel that slides in from the right edge over the page, like the Azure portal's settings and details panes:
 * a title bar with a close button, a scrolling body and optional actions at the bottom. Escape or a click on the
 * backdrop closes it.
 */
export function SidePanel({ open, onClose, title, subtitle, actions, width = 400, children }: SidePanelProps) {
  return (
    <Drawer
      anchor="right"
      open={open}
      onClose={onClose}
      slotProps={{ paper: { sx: { width: { xs: '100%', sm: width } }, 'aria-label': title } }}
    >
      <Box sx={{ display: 'flex', alignItems: 'flex-start', gap: 1, px: 3, py: 2 }}>
        <Box sx={{ flexGrow: 1 }}>
          <Typography variant="h6" component="h2">
            {title}
          </Typography>
          {subtitle && (
            <Typography variant="body2" color="text.secondary">
              {subtitle}
            </Typography>
          )}
        </Box>
        <IconButton aria-label="Close" onClick={onClose} edge="end">
          <CloseIcon />
        </IconButton>
      </Box>
      <Divider />
      <Box sx={{ flexGrow: 1, overflowY: 'auto', px: 3, py: 2 }}>{children}</Box>
      {actions && (
        <>
          <Divider />
          <Box sx={{ display: 'flex', gap: 1, px: 3, py: 2 }}>{actions}</Box>
        </>
      )}
    </Drawer>
  )
}
