import { BrowserRouter, Route, Routes } from 'react-router'
import { AuthGate } from './auth/AuthGate'
import { RoleRoute } from './auth/RoleRoute'
import { AppLayout } from './layout/AppLayout'
import { ActuatorsPage } from './pages/actuators/ActuatorsPage'
import { DashboardPage } from './pages/dashboard/DashboardPage'
import { DevicesPage } from './pages/devices/DevicesPage'
import { HeatingPage } from './pages/heating/HeatingPage'
import { SchedulePage } from './pages/schedule/SchedulePage'
import { UsersPage } from './pages/users/UsersPage'
import { NotFoundPage } from './pages/NotFoundPage'

export function App() {
  return (
    <BrowserRouter>
      <AppRoutes />
    </BrowserRouter>
  )
}

/** The pages behind the sign-in, each open only to the roles its navigation entry names. Needs a router around it. */
export function AppRoutes() {
  return (
    <AuthGate>
      <Routes>
        <Route element={<AppLayout />}>
          <Route index element={<RoleRoute path="/"><DashboardPage /></RoleRoute>} />
          <Route path="heating" element={<RoleRoute path="/heating"><HeatingPage /></RoleRoute>} />
          <Route path="schedule" element={<RoleRoute path="/schedule"><SchedulePage /></RoleRoute>} />
          <Route path="devices" element={<RoleRoute path="/devices"><DevicesPage /></RoleRoute>} />
          <Route path="actuators" element={<RoleRoute path="/actuators"><ActuatorsPage /></RoleRoute>} />
          <Route path="users" element={<RoleRoute path="/users"><UsersPage /></RoleRoute>} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </AuthGate>
  )
}
