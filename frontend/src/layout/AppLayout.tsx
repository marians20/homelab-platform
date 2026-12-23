import HomeIcon from '@mui/icons-material/HomeOutlined'
import MenuIcon from '@mui/icons-material/Menu'
import MenuOpenIcon from '@mui/icons-material/MenuOpen'
import SettingsIcon from '@mui/icons-material/SettingsOutlined'
import AppBar from '@mui/material/AppBar'
import Box from '@mui/material/Box'
import Divider from '@mui/material/Divider'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import LinearProgress from '@mui/material/LinearProgress'
import List from '@mui/material/List'
import ListItemButton from '@mui/material/ListItemButton'
import ListItemIcon from '@mui/material/ListItemIcon'
import ListItemText from '@mui/material/ListItemText'
import { useTheme } from '@mui/material/styles'
import Toolbar from '@mui/material/Toolbar'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import useMediaQuery from '@mui/material/useMediaQuery'
import { useIsFetching, useIsMutating } from '@tanstack/react-query'
import { useState } from 'react'
import { NavLink, Outlet } from 'react-router'
import { LoginErrorSnackbar } from '../auth/LoginErrorSnackbar'
import { useAuth } from '../auth/useAuth'
import { SettingsPanel } from '../settings/SettingsPanel'
import { AccountMenu } from './AccountMenu'
import { HeatingIndicator } from './HeatingIndicator'
import { navigation } from './navigation'
import { usePinnedNavigation } from './usePinnedNavigation'

const drawerWidth = 240
const miniWidth = 64

/** Labels in the drawer: hidden while it is collapsed to icons. */
const labels = '& .MuiListItemText-root, & .nav-title'

/**
 * The page frame: a top bar with the account menu, the navigation drawer on the left (only the pages the account's
 * role may open) and the page in the main zone. A thin progress bar under the top bar shows while any Api call is
 * running.
 *
 * On desktop the drawer is either pinned open, beside the page, or collapsed to its icons. Hovering or tabbing into
 * the collapsed drawer opens it over the page, without moving the page. On phones it slides out from the menu button.
 */
export function AppLayout() {
  const theme = useTheme()
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'))
  const [pinned, setPinned] = usePinnedNavigation()
  const [mobileOpen, setMobileOpen] = useState(false)
  const [settingsOpen, setSettingsOpen] = useState(false)
  const { role } = useAuth()
  const pages = navigation.filter(item => role !== null && item.roles.includes(role))
  // Background polls (meta.background) do not light the activity line, or it would flash every 30 s.
  const busy = useIsFetching({ predicate: q => q.meta?.background !== true }) + useIsMutating() > 0

  const navWidth = pinned ? drawerWidth : miniWidth
  const slide = (properties: string[]) =>
    theme.transitions.create(properties, { duration: theme.transitions.duration.shorter })

  const menuLabel = !isDesktop ? 'Open navigation' : pinned ? 'Collapse navigation' : 'Pin navigation open'

  const drawer = (
    <>
      <Toolbar sx={{ gap: 2, px: '20px !important' }}>
        <HomeIcon color="primary" />
        <Typography className="nav-title" variant="h6" noWrap>
          Homelab
        </Typography>
      </Toolbar>
      <Divider />
      <List component="nav" aria-label="Main" sx={{ px: 1 }}>
        {pages.map(item => (
          <ListItemButton
            key={item.path}
            component={NavLink}
            to={item.path}
            end
            onClick={() => setMobileOpen(false)}
            sx={{ borderRadius: 2, px: 1.5, '&.active': { bgcolor: 'action.selected' } }}
          >
            <ListItemIcon>{item.icon}</ListItemIcon>
            <ListItemText primary={item.label} slotProps={{ primary: { noWrap: true } }} />
          </ListItemButton>
        ))}
      </List>
    </>
  )

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <AppBar
        position="fixed"
        sx={{
          width: { md: `calc(100% - ${navWidth}px)` },
          ml: { md: `${navWidth}px` },
          transition: slide(['width', 'margin']),
          borderBottom: 1,
          borderColor: 'divider',
        }}
      >
        <Toolbar>
          <Tooltip title={menuLabel}>
            <IconButton
              aria-label={menuLabel}
              aria-expanded={isDesktop ? pinned : mobileOpen}
              edge="start"
              onClick={() => (isDesktop ? setPinned(!pinned) : setMobileOpen(true))}
              sx={{ mr: 1 }}
            >
              {isDesktop && pinned ? <MenuOpenIcon /> : <MenuIcon />}
            </IconButton>
          </Tooltip>
          <Typography variant="h6" noWrap sx={{ flexGrow: 1 }}>
            Homelab Platform
          </Typography>
          <HeatingIndicator />
          <Tooltip title="Settings">
            <IconButton aria-label="Settings" onClick={() => setSettingsOpen(true)}>
              <SettingsIcon />
            </IconButton>
          </Tooltip>
          <AccountMenu />
        </Toolbar>
        <LinearProgress
          aria-hidden={!busy}
          sx={{ position: 'absolute', bottom: 0, left: 0, right: 0, height: 2, visibility: busy ? 'visible' : 'hidden' }}
        />
      </AppBar>

      {isDesktop ? (
        <Box sx={{ width: navWidth, flexShrink: 0, transition: slide(['width']) }}>
          <Drawer
            variant="permanent"
            open
            data-pinned={pinned}
            sx={{
              '& .MuiDrawer-paper': {
                width: navWidth,
                overflowX: 'hidden',
                transition: slide(['width', 'box-shadow']),
                [labels]: { opacity: pinned ? 1 : 0, transition: slide(['opacity']) },
                ...(!pinned && {
                  // Open over the page; the short delay keeps a pointer passing by from opening it.
                  '&:hover, &:focus-within': {
                    width: drawerWidth,
                    boxShadow: 8,
                    transitionDelay: '150ms',
                    [labels]: { opacity: 1, transitionDelay: '150ms' },
                  },
                }),
              },
            }}
          >
            {drawer}
          </Drawer>
        </Box>
      ) : (
        <Drawer
          variant="temporary"
          open={mobileOpen}
          onClose={() => setMobileOpen(false)}
          sx={{ '& .MuiDrawer-paper': { width: drawerWidth } }}
        >
          {drawer}
        </Drawer>
      )}

      <Box component="main" sx={{ flexGrow: 1, minWidth: 0, p: { xs: 2, sm: 3 } }}>
        <Toolbar />
        <Outlet />
      </Box>

      <SettingsPanel open={settingsOpen} onClose={() => setSettingsOpen(false)} />
      <LoginErrorSnackbar />
    </Box>
  )
}
