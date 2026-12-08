import { BrowserRouter, Route, Routes } from 'react-router'
import { AppLayout } from './layout/AppLayout'
import { ActuatorsPage } from './pages/actuators/ActuatorsPage'
import { DashboardPage } from './pages/dashboard/DashboardPage'
import { DevicesPage } from './pages/devices/DevicesPage'
import { HeatingPage } from './pages/heating/HeatingPage'
import { SchedulePage } from './pages/schedule/SchedulePage'
import { NotFoundPage } from './pages/NotFoundPage'

export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AppLayout />}>
          <Route index element={<DashboardPage />} />
          <Route path="heating" element={<HeatingPage />} />
          <Route path="schedule" element={<SchedulePage />} />
          <Route path="devices" element={<DevicesPage />} />
          <Route path="actuators" element={<ActuatorsPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </BrowserRouter>
  )
}
