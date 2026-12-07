import { createTheme } from '@mui/material/styles'

/**
 * Light and dark schemes, switched through useColorScheme(). MUI keeps the choice (light, dark or system) in
 * localStorage and marks <html> with the active scheme's class.
 */
export const theme = createTheme({
  cssVariables: { colorSchemeSelector: 'class' },
  colorSchemes: {
    light: { palette: { background: { default: '#f5f7fa' } } },
    dark: { palette: { background: { default: '#0f1115', paper: '#171a21' } } },
  },
  shape: { borderRadius: 10 },
  typography: { fontFamily: 'Roboto, system-ui, sans-serif' },
  components: {
    MuiCard: { defaultProps: { variant: 'outlined' } },
    MuiAppBar: { defaultProps: { elevation: 0, color: 'inherit' } },
  },
})
