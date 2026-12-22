// Logs in for the Lighthouse and axe checks the same way a user does: email and password,
// then the 2FA code from the email. Needs the API running in Development (the seed users of
// DevelopmentDataSeeder) with SMTP__PickupDirectory set, so the email is written as a file
// instead of sent. The end-to-end tests read their login codes the same way (TestMailbox).
import { readdir, readFile, rm } from 'node:fs/promises'
import { join, resolve } from 'node:path'
import { toStorageEntries } from '../src/stores/authSession.ts'
import type { LoginChallenge, LoginResponse, UserRole } from '../src/types/authentication.ts'
import { baseUrl } from './routes.ts'

// Seed users of Server/Data/DevelopmentDataSeeder.cs (development only, all fictitious).
const seedPassword = 'DevWachtwoord123!'
const seedUsers: Partial<Record<UserRole, string>> = {
  Huisarts: 'dev-huisarts@example.test',
  Specialist: 'dev-specialist-1@example.test',
  Patient: 'dev-patient-1@example.test',
  Ziekenhuismedewerker: 'dev-medewerker@example.test',
  Administratiemedewerker: 'dev-administratie@example.test',
  Systeembeheerder: 'dev-systeembeheerder@example.test',
}

/**
 * Folder where the API writes its emails. Defaults to SMTP__PickupDirectory of the 'Tests'
 * launch profile (Server/bin/test-mails); MAIL_PICKUP_DIR overrides it, as the CI does.
 */
const mailDir = process.env.MAIL_PICKUP_DIR
  ? resolve(process.env.MAIL_PICKUP_DIR)
  : resolve(import.meta.dirname, '../../Server/bin/test-mails')

const codePattern = /verificatiecode is: (\d{6})/
const timeoutMs = 15_000

async function listMails(): Promise<Set<string>> {
  try {
    return new Set((await readdir(mailDir)).filter((file) => file.endsWith('.eml')))
  } catch {
    return new Set() // The API creates the folder with the first email.
  }
}

async function post<T>(path: string, body: unknown): Promise<T> {
  // Through the preview server, which forwards /api to the API like nginx does in production.
  const response = await fetch(`${baseUrl}/api/${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    throw new Error(
      `POST /api/${path} returned ${response.status}: ${await response.text()}. ` +
        'Is the API running in Development, and does API_URL point at it?',
    )
  }
  return (await response.json()) as T
}

/** Waits for a new email to this address, deletes it and returns the login code in it. */
async function waitForLoginCode(email: string, before: Set<string>): Promise<string> {
  const deadline = Date.now() + timeoutMs
  while (Date.now() < deadline) {
    for (const file of await listMails()) {
      if (before.has(file)) continue
      const path = join(mailDir, file)
      let text: string
      try {
        // Undo the quoted-printable soft line breaks.
        text = (await readFile(path, 'utf8')).replaceAll('=\r\n', '')
      } catch {
        continue // Still being written; try again on the next round.
      }
      const code = codePattern.exec(text)?.[1]
      if (!text.toLowerCase().includes(`to: ${email}`) || !code) continue
      await rm(path, { force: true })
      return code
    }
    await new Promise((done) => setTimeout(done, 100))
  }
  throw new Error(
    `No login code for ${email} in ${mailDir} within ${timeoutMs / 1000} s. ` +
      'Does the API run with SMTP__PickupDirectory set to this folder (or MAIL_PICKUP_DIR to its folder)?',
  )
}

/**
 * Logs in as the seed user of this role and returns the sessionStorage entries of that session.
 * Logs in again on every call: the JWT is only valid for a few minutes.
 */
export async function loginAs(role: UserRole): Promise<Record<string, string>> {
  const email = seedUsers[role]
  if (!email) throw new Error(`DevelopmentDataSeeder has no user with the role ${role}.`)

  const before = await listMails()
  const challenge = await post<LoginChallenge>('login', { email, password: seedPassword })
  const code = await waitForLoginCode(email, before)
  const session = await post<LoginResponse>('login/verify', {
    challengeId: challenge.challengeId,
    code,
  })
  return toStorageEntries(session)
}

/**
 * Runs in the browser before the app's own scripts on every page load (Playwright addInitScript,
 * Puppeteer evaluateOnNewDocument), so the app starts logged in.
 */
export function storeSession(entries: Record<string, string>): void {
  for (const [key, value] of Object.entries(entries)) sessionStorage.setItem(key, value)
}

/** Throws when the browser did not end on the page itself, e.g. on /login or /403. */
export function assertOnPage(expectedPath: string, finalUrl: string): void {
  const finalPath = new URL(finalUrl).pathname
  if (finalPath !== expectedPath) {
    throw new Error(
      `${expectedPath} ended on ${finalPath} instead, so the page itself was not tested. ` +
        'Check the login and the role of the route.',
    )
  }
}
