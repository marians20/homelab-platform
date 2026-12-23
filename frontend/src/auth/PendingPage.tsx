import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { useQuery } from '@tanstack/react-query'
import { meQuery, type CurrentUser } from '../api/auth'
import { AuthScreen } from './AuthScreen'
import { useSignOut } from './useSignOut'

interface PendingPageProps {
  user: CurrentUser
}

/** Shown to an account that registered but has no role yet: it can only check again or sign out. */
export function PendingPage({ user }: PendingPageProps) {
  const me = useQuery(meQuery)
  const signOut = useSignOut()

  return (
    <AuthScreen title="Waiting for approval">
      <Typography sx={{ mb: 1 }}>
        Hello, <strong>{user.displayName}</strong>.
      </Typography>
      <Typography color="text.secondary">An administrator has to approve your account and give it a role.</Typography>
      {signOut.isError && (
        <Alert severity="error" sx={{ mt: 2 }}>
          {signOut.error.message}
        </Alert>
      )}
      <Stack direction="row" spacing={1} sx={{ mt: 3 }}>
        <Button variant="contained" loading={me.isFetching} onClick={() => void me.refetch()}>
          Check again
        </Button>
        <Button loading={signOut.isPending} onClick={() => signOut.mutate()}>
          Sign out
        </Button>
      </Stack>
    </AuthScreen>
  )
}
