import { isAxiosError } from 'axios'

/**
 * Result of an API operation (such as create, update, or delete).
 * Contains either the expected `data` (on success) or an `error` object (on failure).
 * Always check `result.error` first before accessing `result.data`.
 */
export type ApiResult<T> = { data: T; error: null } | { data: null; error: unknown }

/** Default fallback error message when no specific error detail can be extracted. */
export const DEFAULT_ERROR_MESSAGE = 'Er is iets misgegaan.'

/**
 * Extracts a human-readable error message from an `unknown` caught error.
 * Supports Axios HTTP errors (including RFC 7807 ProblemDetails) as well as standard JS Errors.
 *
 * @param err - The unknown error caught in a try/catch block.
 * @returns A user-friendly error message, or `DEFAULT_ERROR_MESSAGE` as a fallback.
 */
export function messageOf(err: unknown): string {
  // Check if the error originated from a failed Axios HTTP request
  if (isAxiosError(err)) {
    const body = err.response?.data

    // Return the response body directly if the server returned a plain text error message
    if (typeof body === 'string' && body.trim()) return body

    // If the server returned a JSON object, look for common error message fields
    // ('detail' and 'title' are standard in ASP.NET Core ProblemDetails responses)
    if (body && typeof body === 'object') {
      const { message, detail, title } = body as Record<string, unknown>

      for (const candidate of [message, detail, title]) {
        if (typeof candidate === 'string' && candidate.trim()) return candidate
      }
    }
  }

  // Fallback for standard JavaScript Error instances or unknown error types
  return err instanceof Error && err.message ? err.message : DEFAULT_ERROR_MESSAGE
}
