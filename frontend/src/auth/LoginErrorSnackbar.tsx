import Alert from '@mui/material/Alert'
import Snackbar from '@mui/material/Snackbar'
import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'

/**
 * Says why connecting an external provider failed: the server comes back with ?loginError=..., which is shown and
 * taken out of the address.
 */
export function LoginErrorSnackbar() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [error, setError] = useState<string | null>(() => searchParams.get('loginError'))

  useEffect(() => {
    // The server comes back with a full page load, so the message is read once, as the page starts.
    if (!searchParams.has('loginError')) return
    setSearchParams(
      params => {
        params.delete('loginError')
        return params
      },
      { replace: true },
    )
  }, [searchParams, setSearchParams])

  return (
    <Snackbar
      open={error !== null}
      autoHideDuration={10_000}
      onClose={() => setError(null)}
      anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
    >
      <Alert severity="error" variant="filled" onClose={() => setError(null)}>
        {error}
      </Alert>
    </Snackbar>
  )
}
