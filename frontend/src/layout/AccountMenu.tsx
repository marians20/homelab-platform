import FacebookIcon from '@mui/icons-material/Facebook'
import GitHubIcon from '@mui/icons-material/GitHub'
import GoogleIcon from '@mui/icons-material/Google'
import LogoutIcon from '@mui/icons-material/Logout'
import Alert from '@mui/material/Alert'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Chip from '@mui/material/Chip'
import Divider from '@mui/material/Divider'
import IconButton from '@mui/material/IconButton'
import ListItemIcon from '@mui/material/ListItemIcon'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { authProvidersQueryKey, externalSignInUrl, getAuthProviders, type ExternalProvider } from '../api/auth'
import { useAuth } from '../auth/useAuth'
import { useReturnUrl } from '../auth/useReturnUrl'
import { useSignOut } from '../auth/useSignOut'

const providerIcons: Record<ExternalProvider, ReactNode> = {
  Google: <GoogleIcon fontSize="small" />,
  GitHub: <GitHubIcon fontSize="small" />,
  Facebook: <FacebookIcon fontSize="small" />,
}

/**
 * The signed-in account in the top bar: a button with its initial, opening its name, email, role, how it signs in,
 * an item to connect each configured provider it does not use yet, and Sign out.
 */
export function AccountMenu() {
  const { user, role } = useAuth()
  const signOut = useSignOut()
  const returnUrl = useReturnUrl()
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  // Read once the menu first opens.
  const providers = useQuery({
    queryKey: authProvidersQueryKey,
    queryFn: getAuthProviders,
    staleTime: Infinity,
    enabled: anchor !== null,
  })

  if (!user) return null
  const unconnected = (providers.data ?? []).filter(p => !user.logins.includes(p.name))

  return (
    <>
      <Tooltip title="Account">
        <IconButton aria-label="Account" onClick={e => setAnchor(e.currentTarget)} sx={{ ml: 0.5 }}>
          <Avatar sx={{ width: 32, height: 32, fontSize: 16, bgcolor: 'primary.main' }}>
            {user.displayName.charAt(0).toUpperCase()}
          </Avatar>
        </IconButton>
      </Tooltip>
      <Menu
        anchorEl={anchor}
        open={anchor !== null}
        onClose={() => setAnchor(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        <Box sx={{ px: 2, py: 1, minWidth: 220 }}>
          <Typography variant="subtitle1">{user.displayName}</Typography>
          {user.email && (
            <Typography variant="body2" color="text.secondary">
              {user.email}
            </Typography>
          )}
          {role && <Chip size="small" label={role} sx={{ mt: 1 }} />}
          {user.logins.length > 0 && (
            <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
              Signed in with: {user.logins.join(', ')}
            </Typography>
          )}
        </Box>
        <Divider />
        {unconnected.map(provider => (
          <MenuItem key={provider.name} component="a" href={externalSignInUrl(provider.name, returnUrl, true)}>
            <ListItemIcon>{providerIcons[provider.name]}</ListItemIcon>
            Connect {provider.displayName}
          </MenuItem>
        ))}
        {unconnected.length > 0 && <Divider />}
        <MenuItem disabled={signOut.isPending} onClick={() => signOut.mutate()}>
          <ListItemIcon>
            <LogoutIcon fontSize="small" />
          </ListItemIcon>
          Sign out
        </MenuItem>
        {signOut.isError && (
          <Alert severity="error" sx={{ mx: 1, mb: 1 }}>
            {signOut.error.message}
          </Alert>
        )}
      </Menu>
    </>
  )
}
