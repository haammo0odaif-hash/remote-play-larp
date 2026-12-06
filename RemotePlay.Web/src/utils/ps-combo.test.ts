import { describe, expect, it } from 'vitest'
import { initialPsComboState, updatePsCombo } from './ps-combo'

describe('updatePsCombo', () => {
  it('passes other buttons through untouched', () => {
    const r = updatePsCombo(initialPsComboState, 'cross', true)
    expect(r.events).toBeNull()
    expect(r.state).toBe(initialPsComboState)
  })

  it('sends a single stick click as usual', () => {
    const r = updatePsCombo(initialPsComboState, 'l3', true)
    expect(r.events).toBeNull()
    const r2 = updatePsCombo(r.state, 'l3', false)
    expect(r2.events).toBeNull()
    expect(r2.state.held.size).toBe(0)
  })

  it('turns L3 + R3 into a PS press and releases PS when either is let go', () => {
    const a = updatePsCombo(initialPsComboState, 'l3', true)
    const b = updatePsCombo(a.state, 'r3', true)
    expect(b.events).toEqual([['l3', 'release'], ['r3', 'release'], ['ps', 'press']])
    expect(b.state.active).toBe(true)

    const c = updatePsCombo(b.state, 'r3', false)
    expect(c.events).toEqual([['ps', 'release']])
    expect(c.state.active).toBe(false)

    // The remaining stick's release is swallowed, not sent as a stray L3 release
    const d = updatePsCombo(c.state, 'l3', false)
    expect(d.events).toBeNull()
    expect(d.state.held.size).toBe(0)
  })

  it('does not mutate the previous state', () => {
    const a = updatePsCombo(initialPsComboState, 'l3', true)
    expect(initialPsComboState.held.size).toBe(0)
    expect(a.state.held.has('l3')).toBe(true)
  })
})
