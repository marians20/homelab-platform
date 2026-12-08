# Homelab frontend

React app for the Homelab Platform Api: a dashboard of the temperature sensors and their values, updated live, and a page of all the Home Assistant devices.

Vite + TypeScript, Material UI (with MUI X Charts for the sparklines), React Router, TanStack Query, and SignalR for the live readings.

## Run

Needs Node 22+. The Api must be running (Docker or IDE).

```shell
cd frontend
npm install
npm run dev        # http://localhost:5173
```

The app calls the Api at `VITE_API_URL`, `http://localhost:5080` (the Api in Docker) by default. For an Api run from
the IDE, create `frontend/.env.local` (git-ignored):

```shell
VITE_API_URL=http://localhost:5114
```

The Api only answers origins listed in `Cors:AllowedOrigins` (`src/Api/appsettings.json`): `http://localhost:5173`
(the dev server).

| Command | Does |
|---|---|
| `npm run dev` | Dev server with hot reload |
| `npm test` | Unit and component tests (Vitest, Testing Library, jsdom) |
| `npm run lint` | oxlint |
| `npm run build` | Type-check and build to `dist/` |

In Docker (`docker compose up -d --build frontend`) nginx serves the build at port 8080 and proxies `/api` and `/hubs` to
the Api container. `VITE_API_URL` is empty there, so the browser calls the page's own origin: it works from any host
name (`localhost` or the server's address on the network) without CORS.

## Layout

| Path | What |
|---|---|
| `src/layout/AppLayout.tsx` | Top bar, left navigation drawer, main zone, Api activity bar. On desktop the menu button pins the drawer open or collapses it to icons (remembered in the browser); the collapsed drawer opens over the page on hover or keyboard focus. On phones it slides out |
| `src/layout/navigation.tsx` | The drawer's pages. Add one here and its route in `src/App.tsx` |
| `src/components/SidePanel.tsx` | Azure-style panel that slides in from the right: title, close, scrolling body, actions |
| `src/components/Loader.tsx` | Centered spinner for loading content |
| `src/settings/SettingsPanel.tsx` | Settings in a `SidePanel`: theme light / dark / auto, saved in the browser |
| `src/pages/dashboard/` | The landing page: sensors grouped by area, each with a chart of its last 24 hours, live indicator, discovery |
| `src/pages/heating/` | The heating: the boiler (on or off and why), the switch that turns heating on or off, and a card per zone with its temperature, target, what decided it, whether it leads or calls for heat, and hold (in a `SidePanel`) / boost. Refreshed every 30 s |
| `src/pages/schedule/` | The heating's set-up: level temperatures; each zone's week as a timeline (`WeekTimeline`, blocks from `weekBlocks.ts`, which carries points across midnight and the week like the controller); and in the `SidePanel`, the program editor (days, time, level, lead, live preview, copy from another zone), zones (name, minimum, sensors, own level temperatures, delete), holidays and away, and the controller's settings |
| `src/pages/devices/` | Every Home Assistant device, grouped by area, with search and a "Show system" toggle; a click opens its entities in a `SidePanel`. `deviceKinds.tsx` picks each device's icon and label: ordered rules, first match wins |
| `src/pages/actuators/` | The execution elements: every Home Assistant switch with its state, an on/off switch and its kind; boilers in a "Heating" section on top. While heating is on, the boiler's switch is locked ("Controlled by heating"). Refreshed every 30 s |
| `src/utils/` | `groupByArea` ("No area" last), `timeAgo` ("5 minutes ago"), `useNow` (the time, refreshed on an interval) |
| `src/api/` | Api calls (`http.ts`, `sensors.ts`, `devices.ts`, `actuators.ts`, `heating.ts`) and the live readings hook (`useLiveSensorReadings.ts`) |

## How live values work

The dashboard loads `GET /api/v1/sensors`, then connects to the Api's SignalR hub `/hubs/sensors`. Each reading the
Worker publishes reaches the Api through RabbitMQ and is pushed to the browser, where it replaces that sensor's
value in the query cache and extends its 24-hour chart. The chip next to the title shows the connection: **Live**, **Connecting** or **Offline**.
After a reconnect the list is reloaded, since readings may have been missed.

## Using the side panel

```tsx
const [open, setOpen] = useState(false)

<SidePanel open={open} onClose={() => setOpen(false)} title="Sensor" actions={<Button onClick={save}>Save</Button>}>
  …
</SidePanel>
```
