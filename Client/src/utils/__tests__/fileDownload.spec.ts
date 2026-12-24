import { afterEach, describe, expect, it, vi } from 'vitest'
import { deliverFile, opensInBrowser, openViewerTab } from '../fileDownload'

afterEach(() => {
  vi.restoreAllMocks()
  vi.useRealTimers()
})

describe('opensInBrowser', () => {
  it('opens a PDF in the browser, whatever the letter case', () => {
    expect(opensInBrowser('application/pdf')).toBe(true)
    expect(opensInBrowser('Application/PDF')).toBe(true)
  })

  it('downloads images and other types directly', () => {
    expect(opensInBrowser('image/png')).toBe(false)
    expect(opensInBrowser('application/zip')).toBe(false)
  })
})

describe('openViewerTab', () => {
  it('opens an empty tab for a PDF', () => {
    const tab = {} as Window
    const open = vi.spyOn(window, 'open').mockReturnValue(tab)

    expect(openViewerTab('application/pdf')).toBe(tab)
    expect(open).toHaveBeenCalledWith('', '_blank')
  })

  it('opens no tab for an image', () => {
    const open = vi.spyOn(window, 'open')

    expect(openViewerTab('image/jpeg')).toBeNull()
    expect(open).not.toHaveBeenCalled()
  })
})

describe('deliverFile', () => {
  it('shows the file in the opened tab and releases the address after a while', () => {
    vi.useFakeTimers()
    const create = vi.fn<() => string>(() => 'blob:pdf')
    const revoke = vi.fn<(url: string) => void>()
    vi.stubGlobal('URL', { createObjectURL: create, revokeObjectURL: revoke })
    const tab = { location: { href: '' } } as unknown as Window

    deliverFile(new Blob(['x']), 'uitslag.pdf', 'application/pdf', tab)

    expect(tab.location.href).toBe('blob:pdf')
    expect(revoke).not.toHaveBeenCalled()
    vi.advanceTimersByTime(60_000)
    expect(revoke).toHaveBeenCalledWith('blob:pdf')
    vi.unstubAllGlobals()
  })

  it('downloads the file under its own name when there is no tab', () => {
    const create = vi.fn<() => string>(() => 'blob:img')
    const revoke = vi.fn<(url: string) => void>()
    vi.stubGlobal('URL', { createObjectURL: create, revokeObjectURL: revoke })
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    const append = vi.spyOn(document.body, 'appendChild')

    deliverFile(new Blob(['x']), 'foto.png', 'image/png', null)

    const link = append.mock.calls[0]![0] as HTMLAnchorElement
    expect(link.download).toBe('foto.png')
    expect(click).toHaveBeenCalledTimes(1)
    expect(revoke).toHaveBeenCalledWith('blob:img')
    vi.unstubAllGlobals()
  })
})
