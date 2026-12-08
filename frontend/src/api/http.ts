import { apiUrl } from '../config'

/** An Api error, carrying the Problem Details title and detail when the Api sent them. */
export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

/** Calls the Api and parses its JSON answer. Throws ApiError on a non-2xx status. */
export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(`${apiUrl}${path}`, { ...init, headers: { Accept: 'application/json', ...init?.headers } })
  } catch {
    throw new ApiError(0, `The Api at ${apiUrl} is unreachable.`)
  }

  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const message = problem?.detail ?? problem?.title ?? `${response.status} ${response.statusText}`
    throw new ApiError(response.status, message)
  }

  return (await response.json()) as T
}
