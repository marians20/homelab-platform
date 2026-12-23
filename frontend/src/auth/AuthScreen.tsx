import HomeIcon from '@mui/icons-material/HomeOutlined'
import Box from '@mui/material/Box'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'

interface AuthScreenProps {
  title: string
  children: ReactNode
}

/** A card in the middle of an empty page, for the screens shown before the app: sign-in, waiting for approval. */
export function AuthScreen({ title, children }: AuthScreenProps) {
  return (
    <Box sx={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center', p: 2 }}>
      <Card component="main" sx={{ width: '100%', maxWidth: 420 }}>
        <CardContent sx={{ p: { xs: 3, sm: 4 } }}>
          <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', mb: 3 }}>
            <HomeIcon color="primary" />
            <Typography variant="h6" component="p">
              Homelab Platform
            </Typography>
          </Stack>
          <Typography variant="h5" component="h1" sx={{ mb: 2 }}>
            {title}
          </Typography>
          {children}
        </CardContent>
      </Card>
    </Box>
  )
}
