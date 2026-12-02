import { describe, expect, it } from 'vitest'
import { clampNumber, DEFAULT_CONTROLLER_OVERLAY } from './controller-overlay'

describe('controller overlay limits', () => {
  it('clamps invalid or extreme values', () => {
    expect(clampNumber(0.1, 0.75, 1.25, 1)).toBe(0.75)
    expect(clampNumber(2, 0.75, 1.25, 1)).toBe(1.25)
    expect(clampNumber(Number.NaN, 0.25, 1, 0.72)).toBe(0.72)
  })

  it('provides conservative iPad defaults', () => {
    expect(DEFAULT_CONTROLLER_OVERLAY.scale).toBe(1)
    expect(DEFAULT_CONTROLLER_OVERLAY.opacity).toBeGreaterThanOrEqual(0.25)
    expect(DEFAULT_CONTROLLER_OVERLAY.stickSize).toBeGreaterThanOrEqual(92)
  })
})
