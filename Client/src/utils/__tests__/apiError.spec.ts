import { describe, it, expect } from 'vitest'
import axios from 'axios'
import { getApiErrorMessage, getApiErrorStatus } from '@/utils/apiError'

function apiError(status: number, data: unknown) {
  const error = new axios.AxiosError('Request failed')
  error.response = {
    data,
    status,
    statusText: '',
    headers: {},
    config: { headers: new axios.AxiosHeaders() },
  }
  return error
}

describe('getApiErrorMessage', () => {
  it('uses a plain text message from the server', () => {
    expect(getApiErrorMessage(apiError(409, 'Dit tijdslot is bezet.'))).toBe(
      'Dit tijdslot is bezet.',
    )
  })

  it('joins ASP.NET validation errors', () => {
    const body = {
      title: 'One or more validation errors occurred.',
      errors: { Reason: ['De reden is verplicht.'], StartTime: ['Ongeldige datum.'] },
    }

    expect(getApiErrorMessage(apiError(400, body))).toBe('De reden is verplicht. Ongeldige datum.')
  })

  it('prefers detail over title in ProblemDetails', () => {
    expect(
      getApiErrorMessage(apiError(404, { title: 'Not Found', detail: 'De patiënt bestaat niet.' })),
    ).toBe('De patiënt bestaat niet.')
  })

  it('explains a server error without a body', () => {
    expect(getApiErrorMessage(apiError(500, ''))).toContain('op de server')
  })

  it('explains a missing connection', () => {
    expect(getApiErrorMessage(new axios.AxiosError('Network Error'))).toContain('geen verbinding')
  })

  it('returns undefined for errors that do not come from the API', () => {
    expect(getApiErrorMessage(new Error('boom'))).toBeUndefined()
  })
})

describe('getApiErrorStatus', () => {
  it('returns the status code of an API error', () => {
    expect(getApiErrorStatus(apiError(409, ''))).toBe(409)
    expect(getApiErrorStatus(new Error('boom'))).toBeUndefined()
  })
})
