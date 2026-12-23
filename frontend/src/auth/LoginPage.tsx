import FacebookIcon from '@mui/icons-material/Facebook'
import GitHubIcon from '@mui/icons-material/GitHub'
import GoogleIcon from '@mui/icons-material/Google'
import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Divider from '@mui/material/Divider'
import Link from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import {
  authProvidersQueryKey,
  externalSignInUrl,
  getAuthProviders,
  register,
  setSession,
  signIn,
  type ExternalProvider,
} from '../api/auth'
import { AuthScreen } from './AuthScreen'
import { useReturnUrl } from './useReturnUrl'

type Mode = 'signIn' | 'register'

const providerIcons: Record<ExternalProvider, ReactNode> = {
  Google: <GoogleIcon />,
  GitHub: <GitHubIcon />,
  Facebook: <FacebookIcon />,
}

/**
 * The login screen, shown while nobody is signed in: sign in with an email and a password, create an account, or
 * continue with one of the external providers the server has configured. A failed external sign-in comes back with
 * ?loginError=..., which is shown here and taken out of the address.
 */
export function LoginPage() {
  const queryClient = useQueryClient()
  const [searchParams, setSearchParams] = useSearchParams()
  const providers = useQuery({ queryKey: authProvidersQueryKey, queryFn: getAuthProviders })
  const [mode, setMode] = useState<Mode>('signIn')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [error, setError] = useState<string | null>(() => searchParams.get('loginError'))

  useEffect(() => {
    if (searchParams.has('loginError')) {
      setSearchParams(
        params => {
          params.delete('loginError')
          return params
        },
        { replace: true },
      )
    }
  }, [searchParams, setSearchParams])

  const submit = useMutation({
    mutationFn: () => (mode === 'signIn' ? signIn(email, password) : register({ email, password, displayName })),
    onSuccess: user => setSession(queryClient, user),
    onError: e => setError(e.message),
  })

  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    submit.mutate()
  }

  const switchMode = (next: Mode) => {
    setMode(next)
    setError(null)
  }

  // The provider sends the browser back here, to the page that was asked for.
  const returnUrl = useReturnUrl()
  const registering = mode === 'register'

  return (
    <AuthScreen title={registering ? 'Create an account' : 'Sign in'}>
      <Stack component="form" spacing={2} onSubmit={onSubmit}>
        {error && <Alert severity="error">{error}</Alert>}
        {registering && (
          <TextField
            label="Display name"
            value={displayName}
            onChange={e => setDisplayName(e.target.value)}
            required
            autoComplete="name"
          />
        )}
        <TextField
          label="Email"
          type="email"
          value={email}
          onChange={e => setEmail(e.target.value)}
          required
          autoComplete="email"
        />
        <TextField
          label="Password"
          type="password"
          value={password}
          onChange={e => setPassword(e.target.value)}
          required
          autoComplete={registering ? 'new-password' : 'current-password'}
        />
        <Button type="submit" variant="contained" size="large" loading={submit.isPending}>
          {registering ? 'Create account' : 'Sign in'}
        </Button>
        {registering && (
          <Typography variant="body2" color="text.secondary">
            An administrator approves new accounts before they can use the app.
          </Typography>
        )}
      </Stack>

      <Typography variant="body2" sx={{ mt: 2 }}>
        {registering ? 'Already have an account? ' : 'New here? '}
        <Link component="button" type="button" onClick={() => switchMode(registering ? 'signIn' : 'register')}>
          {registering ? 'Sign in' : 'Create an account'}
        </Link>
      </Typography>

      {providers.data && providers.data.length > 0 && (
        <>
          <Divider sx={{ my: 3 }}>or</Divider>
          <Stack spacing={1}>
            {providers.data.map(provider => (
              <Button
                key={provider.name}
                variant="outlined"
                size="large"
                startIcon={providerIcons[provider.name]}
                href={externalSignInUrl(provider.name, returnUrl)}
              >
                Continue with {provider.displayName}
              </Button>
            ))}
          </Stack>
        </>
      )}
    </AuthScreen>
  )
}
