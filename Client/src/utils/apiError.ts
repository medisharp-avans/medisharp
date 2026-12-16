import axios from 'axios'

/**
 * Leest uit een fout van de API een melding die de gebruiker begrijpt.
 *
 * De server geeft fouten op verschillende manieren terug: als platte tekst (`return Conflict("…")`),
 * als ProblemDetails (`{ title, detail }`) of als validatiefouten van ASP.NET (`{ errors: { veld: [...] } }`).
 * Zonder bruikbare tekst kiest deze functie een melding die past bij de statuscode.
 *
 * @param err - De opgevangen fout, meestal een AxiosError.
 * @returns De melding, of `undefined` als het geen fout van de API is.
 */
export function getApiErrorMessage(err: unknown): string | undefined {
  if (!axios.isAxiosError(err)) return undefined

  // Geen antwoord: de server is niet bereikbaar of de verbinding viel weg.
  if (!err.response) {
    return 'Er is geen verbinding met de server. Controleer je internetverbinding en probeer het opnieuw.'
  }

  const data: unknown = err.response.data

  if (typeof data === 'string' && data.trim()) return data

  if (typeof data === 'object' && data !== null) {
    const body = data as Record<string, unknown>

    if (typeof body.errors === 'object' && body.errors !== null) {
      const messages = Object.values(body.errors as Record<string, unknown>)
        .flat()
        .filter((m): m is string => typeof m === 'string')
      if (messages.length) return messages.join(' ')
    }

    for (const key of ['detail', 'message', 'title'] as const) {
      const value = body[key]
      if (typeof value === 'string' && value.trim()) return value
    }
  }

  switch (err.response.status) {
    case 400:
      return 'Niet alle gegevens zijn goed ingevuld. Controleer de velden en probeer het opnieuw.'
    case 401:
      return 'Je bent niet (meer) ingelogd. Log opnieuw in en probeer het nog eens.'
    case 403:
      return 'Je hebt geen toestemming om dit te doen.'
    case 404:
      return 'De gegevens zijn niet gevonden. Misschien zijn ze net verwijderd.'
    case 409:
      return 'Dit kan niet meer: iemand anders heeft de gegevens net gewijzigd. Probeer het opnieuw.'
    default:
      return err.response.status >= 500
        ? 'Er ging iets mis op de server. Probeer het later opnieuw.'
        : undefined
  }
}

/** De HTTP-statuscode van een API-fout, of `undefined` als het geen API-fout is. */
export function getApiErrorStatus(err: unknown): number | undefined {
  return axios.isAxiosError(err) ? err.response?.status : undefined
}
