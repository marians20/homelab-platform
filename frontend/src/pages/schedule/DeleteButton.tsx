import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import Button from '@mui/material/Button'
import { useState } from 'react'

interface DeleteButtonProps {
  /** What is deleted, e.g. "zone". */
  what: string
  busy: boolean
  onDelete: () => void
}

/** A delete button that asks for a second click before it deletes. */
export function DeleteButton({ what, busy, onDelete }: DeleteButtonProps) {
  const [armed, setArmed] = useState(false)
  return (
    <Button
      color="error"
      startIcon={<DeleteIcon />}
      disabled={busy}
      onClick={() => (armed ? onDelete() : setArmed(true))}
      onBlur={() => setArmed(false)}
      sx={{ ml: 'auto' }}
    >
      {armed ? `Click again to delete the ${what}` : `Delete ${what}`}
    </Button>
  )
}
