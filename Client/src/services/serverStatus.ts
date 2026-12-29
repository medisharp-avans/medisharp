/**
 * Checks whether the API answers at all. `/api/features` is anonymous and cheap, and a plain
 * `fetch` is used on purpose: the axios instance would redirect to the error page again.
 */
export async function isServerReachable(): Promise<boolean> {
  try {
    const res = await fetch('/api/features', { cache: 'no-store' })
    return res.ok
  } catch {
    return false
  }
}
