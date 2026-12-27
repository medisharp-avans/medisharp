// Gives a file the user asked for. A PDF opens in a new tab, where the browser's viewer lets the user
// read it first and save it if they want to. Other types (images, documents) download straight away.

const OPENS_IN_BROWSER = ['application/pdf']

export function opensInBrowser(contentType: string): boolean {
  return OPENS_IN_BROWSER.includes(contentType.toLowerCase())
}

/**
 * Opens the empty tab for a file that opens in the browser. Call it straight from the click: a tab that is
 * opened after the file has loaded is blocked as a pop-up. Returns null for types that download directly,
 * and when the browser blocks the tab (the file then downloads instead).
 */
export function openViewerTab(contentType: string): Window | null {
  return opensInBrowser(contentType) ? window.open('', '_blank') : null
}

/** Shows the file in the tab that was opened for it, or downloads it when there is no tab. */
export function deliverFile(blob: Blob, fileName: string, contentType: string, tab: Window | null) {
  if (tab) {
    const url = URL.createObjectURL(new Blob([blob], { type: contentType }))
    tab.location.href = url
    // The tab needs the address for as long as it shows the file.
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
    return
  }

  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  document.body.appendChild(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}
