/** Base URL of the Api: VITE_API_URL (e.g. from .env.local), else the Api in Docker. */
export const apiUrl = (import.meta.env.VITE_API_URL ?? 'http://localhost:5080').replace(/\/+$/, '')
