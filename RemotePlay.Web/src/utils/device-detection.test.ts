import { afterEach, describe, expect, it, vi } from 'vitest'
import { isMobileDevice } from './device-detection'
import { loadOnScreenControlsEnabled, saveOnScreenControlsEnabled } from './controller-overlay'

const MAC_UA = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15'

function stubBrowser(maxTouchPoints: number) {
  vi.stubGlobal('window', { innerWidth: 1180, innerHeight: 820 })
  vi.stubGlobal('navigator', { userAgent: MAC_UA, vendor: 'Apple Computer, Inc.', maxTouchPoints })
}

describe('isMobileDevice', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('treats iPad Safari (Mac user agent + touch screen) as mobile', () => {
    stubBrowser(5)
    expect(isMobileDevice()).toBe(true)
  })

  it('keeps a real Mac as desktop', () => {
    stubBrowser(0)
    expect(isMobileDevice()).toBe(false)
  })
})

describe('on-screen controls setting', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('is on by default and remembers being turned off', () => {
    const store = new Map<string, string>()
    vi.stubGlobal('window', {
      localStorage: { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => store.set(k, v) },
    })
    expect(loadOnScreenControlsEnabled()).toBe(true)
    saveOnScreenControlsEnabled(false)
    expect(loadOnScreenControlsEnabled()).toBe(false)
    saveOnScreenControlsEnabled(true)
    expect(loadOnScreenControlsEnabled()).toBe(true)
  })
})
