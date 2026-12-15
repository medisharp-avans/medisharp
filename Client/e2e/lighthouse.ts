// Runs Lighthouse against every route of the built app and saves the results where Lighthouse CI
// expects them (.lighthouseci/), so `lhci upload` and `lhci assert` (see lighthouserc.cjs) can
// report on and check them. Lighthouse CI cannot collect itself here: most pages need a login,
// and the app keeps that in sessionStorage, which a separate Lighthouse tab would not have.
// Starts its own `vite preview` server, so run `npm run build` first. Pages that need a login
// are tested logged in (see auth.ts), so the API must be running too.
import { mkdir, rm, writeFile } from 'node:fs/promises'
import lighthouse, { desktopConfig, generateReport } from 'lighthouse'
import puppeteer from 'puppeteer-core'
import { preview } from 'vite'
import { assertOnPage, loginAs, storeSession } from './auth.ts'
import { baseUrl, pages, previewPort, reportName } from './routes.ts'

const resultDir = new URL('../.lighthouseci/', import.meta.url)

// Start clean, like `lhci collect` does, so old results are not uploaded or checked again.
await rm(resultDir, { recursive: true, force: true })
await mkdir(resultDir, { recursive: true })

const server = await preview({ preview: { port: previewPort, strictPort: true } })
// The installed Google Chrome, the same as the axe check; GitHub runners ship with Chrome.
const browser = await puppeteer.launch({
  channel: 'chrome',
  headless: true,
  args: ['--no-sandbox'],
})

try {
  for (const [index, { path, role }] of pages.entries()) {
    // A fresh tab per page; the login is put in sessionStorage before the app starts.
    const page = await browser.newPage()
    if (role) await page.evaluateOnNewDocument(storeSession, await loginAs(role))

    const result = await lighthouse(baseUrl + path, { output: 'json' }, desktopConfig, page)
    await page.close()
    if (!result) throw new Error(`Lighthouse returned no result for ${path}.`)

    const { lhr } = result
    if (lhr.runtimeError)
      throw new Error(`Lighthouse failed on ${path}: ${lhr.runtimeError.message}`)
    assertOnPage(path, lhr.finalDisplayedUrl)

    // File names as Lighthouse CI writes them (lhr-<number>.json/.html).
    const name = `lhr-${Date.now()}-${index}`
    await writeFile(new URL(`${name}.json`, resultDir), JSON.stringify(lhr))
    await writeFile(new URL(`${name}.html`, resultDir), generateReport(lhr, 'html'))

    const scores = Object.values(lhr.categories)
      .map((category) => `${category.title} ${Math.round((category.score ?? 0) * 100)}`)
      .join(', ')
    console.log(`✔ ${role ? `${path} (${role})` : path} [${reportName(path)}]: ${scores}`)
  }
} finally {
  await browser.close()
  await server.close()
}
