import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import { useQuery } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { meQuery } from '../api/auth'
import { Loader } from '../components/Loader'
import { AuthScreen } from './AuthScreen'
import { LoginPage } from './LoginPage'
import { PendingPage } from './PendingPage'

interface AuthGateProps {
  /** The app, shown once an approved account is signed in. */
  children: ReactNode
}

/** Shows the app only to an approved account: the login screen while signed out, a waiting screen while pending. */
export function AuthGate({ children }: AuthGateProps) {
  const me = useQuery(meQuery)

  if (me.isPending) return <Loader label="Signing in…" />
  if (me.isError) {
    return (
      <AuthScreen title="Sign in">
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void me.refetch()}>
              Retry
            </Button>
          }
        >
          Could not reach the Api: {me.error.message}
        </Alert>
      </AuthScreen>
    )
  }
  if (me.data === null) return <LoginPage />
  if (me.data.role === null) return <PendingPage user={me.data} />
  return children
}
