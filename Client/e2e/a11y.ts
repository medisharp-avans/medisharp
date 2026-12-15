// Runs axe-core accessibility checks (WCAG 2.2 AA) against every route of the built app.
// Starts its own `vite preview` server, so run `npm run build` first. Pages that need a login
// are tested logged in (see auth.ts), so the API must be running too.
// Writes a JSON report per route to ./a11y-reports and exits 1 on any violation.
import { mkdir, writeFile } from 'node:fs/promises'
import { preview } from 'vite'
import { chromium } from 'playwright'
import { AxeBuilder } from '@axe-core/playwright'
import { assertOnPage, loginAs, storeSession } from './auth.ts'
import { baseUrl, pages, previewPort, reportName } from './routes.ts'

const reportDir = new URL('../a11y-reports/', import.meta.url)

await mkdir(reportDir, { recursive: true })
const server = await preview({ preview: { port: previewPort, strictPort: true } })
// Use the installed Google Chrome (also used by Lighthouse) instead of
// downloading Playwright's own browser; GitHub runners ship with Chrome.
const browser = await chromium.launch({ channel: 'chrome' })
let hasViolations = false

try {
  for (const { path, role } of pages) {
    // A fresh context per page, so no login or other state leaks from the previous page.
    const context = await browser.newContext()
    if (role) await context.addInitScript(storeSession, await loginAs(role))
    const page = await context.newPage()

    await page.goto(baseUrl + path, { waitUntil: 'networkidle' })
    assertOnPage(path, page.url())
    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze()
    await context.close()

    await writeFile(
      new URL(`${reportName(path)}.json`, reportDir),
      JSON.stringify(results, null, 2),
    )

    const label = role ? `${path} (${role})` : path
    if (results.violations.length === 0) {
      console.log(`✔ ${label}`)
      continue
    }
    hasViolations = true
    console.log(`✘ ${label}: ${results.violations.length} violation(s)`)
    for (const violation of results.violations) {
      console.log(
        `  - [${violation.impact}] ${violation.id}: ${violation.help} (${violation.nodes.length} element(s))`,
      )
    }
  }
} finally {
  await browser.close()
  await server.close()
}

process.exit(hasViolations ? 1 : 0)
