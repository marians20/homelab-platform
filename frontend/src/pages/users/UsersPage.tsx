import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import MenuItem from '@mui/material/MenuItem'
import Paper from '@mui/material/Paper'
import Snackbar from '@mui/material/Snackbar'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableContainer from '@mui/material/TableContainer'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { roles, type Role } from '../../api/auth'
import { deleteUser, getUsers, setUserRole, usersQueryKey, type User } from '../../api/users'
import { useAuth } from '../../auth/useAuth'
import { Loader } from '../../components/Loader'
import { DeleteButton } from '../schedule/DeleteButton'

type Change = { user: User } & ({ role: Role | null } | { delete: true })

/** The value of the role select for an account waiting for approval. */
const pending = 'Pending'

const date = (iso: string) => new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })

/**
 * The accounts, for administrators: who they are, how they sign in, and their role. Accounts waiting for approval
 * come first; giving one a role lets it in. Your own account cannot be changed or deleted here.
 */
export function UsersPage() {
  const queryClient = useQueryClient()
  const { user: me } = useAuth()
  const users = useQuery({ queryKey: usersQueryKey, queryFn: getUsers })
  const [message, setMessage] = useState<{ severity: 'success' | 'error'; text: string } | null>(null)

  const change = useMutation({
    mutationFn: (c: Change): Promise<unknown> => ('delete' in c ? deleteUser(c.user.id) : setUserRole(c.user.id, c.role)),
    onSuccess: (_, c) => {
      setMessage({
        severity: 'success',
        text:
          'delete' in c
            ? `${c.user.displayName} deleted.`
            : c.role === null
              ? `${c.user.displayName} waits for approval again.`
              : `${c.user.displayName} is now ${c.role}.`,
      })
      void queryClient.invalidateQueries({ queryKey: usersQueryKey })
    },
    onError: e => setMessage({ severity: 'error', text: e.message }),
  })

  // Waiting for approval first, then by name.
  const sorted = useMemo(
    () =>
      [...(users.data ?? [])].sort(
        (a, b) => Number(a.role !== null) - Number(b.role !== null) || a.displayName.localeCompare(b.displayName),
      ),
    [users.data],
  )

  return (
    <>
      <Typography variant="h5" component="h1" sx={{ mb: 3 }}>
        Users
      </Typography>

      {users.isPending ? (
        <Loader label="Reading the accounts…" />
      ) : users.isError ? (
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void users.refetch()}>
              Retry
            </Button>
          }
        >
          Could not load the accounts: {users.error.message}
        </Alert>
      ) : (
        <TableContainer component={Paper}>
          <Table aria-label="Accounts">
            <TableHead>
              <TableRow>
                <TableCell>Name</TableCell>
                <TableCell>Signs in with</TableCell>
                <TableCell>Created</TableCell>
                <TableCell>Last sign-in</TableCell>
                <TableCell>Role</TableCell>
                <TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {sorted.map(user => {
                const own = user.id === me?.id
                const busy = change.isPending && change.variables.user.id === user.id
                return (
                  <TableRow key={user.id} aria-label={user.displayName}>
                    <TableCell>
                      <Stack direction="row" spacing={1} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
                        <Typography variant="body2" sx={{ fontWeight: 500 }}>
                          {user.displayName}
                        </Typography>
                        {own && <Chip size="small" variant="outlined" label="You" />}
                        {user.role === null && <Chip size="small" color="warning" label="Waiting for approval" />}
                      </Stack>
                      {user.email && (
                        <Typography variant="body2" color="text.secondary">
                          {user.email}
                        </Typography>
                      )}
                    </TableCell>
                    <TableCell>
                      <Stack direction="row" spacing={0.5} useFlexGap sx={{ flexWrap: 'wrap' }}>
                        {user.logins.map(login => (
                          <Chip key={login} size="small" variant="outlined" label={login} />
                        ))}
                      </Stack>
                    </TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>{date(user.createdAt)}</TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>{user.lastLoginAt ? date(user.lastLoginAt) : 'Never'}</TableCell>
                    <TableCell>
                      <TextField
                        select
                        size="small"
                        value={user.role ?? pending}
                        disabled={own || busy}
                        onChange={e =>
                          change.mutate({ user, role: e.target.value === pending ? null : (e.target.value as Role) })
                        }
                        slotProps={{ select: { SelectDisplayProps: { 'aria-label': `Role of ${user.displayName}` } } }}
                        sx={{ minWidth: 130 }}
                      >
                        <MenuItem value={pending}>Pending</MenuItem>
                        {[...roles].reverse().map(role => (
                          <MenuItem key={role} value={role}>
                            {role}
                          </MenuItem>
                        ))}
                      </TextField>
                    </TableCell>
                    <TableCell align="right">
                      <DeleteButton
                        what="account"
                        busy={own || busy}
                        onDelete={() => change.mutate({ user, delete: true })}
                      />
                    </TableCell>
                  </TableRow>
                )
              })}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <Snackbar
        open={message !== null}
        autoHideDuration={6000}
        onClose={() => setMessage(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert severity={message?.severity ?? 'success'} variant="filled" onClose={() => setMessage(null)}>
          {message?.text}
        </Alert>
      </Snackbar>
    </>
  )
}
