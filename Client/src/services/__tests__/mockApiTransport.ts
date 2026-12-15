import { AxiosError, type AxiosResponse } from 'axios'
import api from '@/services/api'

const originalAdapter = api.defaults.adapter

/** Simulates a response at the transport boundary while keeping the real Axios interceptors. */
export function useApiTransport(
  transport: (url: string, options: RequestInit) => Promise<Response>,
) {
  api.defaults.adapter = async (config) => {
    const headers = new Headers()
    for (const [name, value] of Object.entries(config.headers.toJSON())) {
      headers.set(name, String(value))
    }
    const result = await transport(api.getUri(config), {
      method: config.method?.toUpperCase(),
      body: config.data,
      headers,
      signal: config.signal as AbortSignal | undefined,
    })
    let data: unknown
    try {
      data = await result.json()
    } catch {
      data = undefined
    }
    const response: AxiosResponse = {
      data,
      headers: {},
      status: result.status,
      statusText: '',
      config,
    }
    if (config.validateStatus && !config.validateStatus(result.status)) {
      throw new AxiosError('Test response', undefined, config, undefined, response)
    }
    return response
  }
}

export function resetApiTransport() {
  api.defaults.adapter = originalAdapter
}
