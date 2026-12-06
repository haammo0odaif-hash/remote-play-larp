// Clicking both sticks (L3 + R3) presses PS: iPadOS keeps the controller's home button for itself,
// so the browser never receives it.
const COMBO_BUTTONS = new Set(['l3', 'r3'])

export type ButtonAction = 'press' | 'release'
export type ButtonEvent = readonly [button: string, action: ButtonAction]

export interface PsComboState {
  readonly held: ReadonlySet<string>
  readonly active: boolean
}

export const initialPsComboState: PsComboState = { held: new Set(), active: false }

/**
 * Returns the next state and, when the combo takes over, the button events to send instead of the
 * default one. `events === null` means: send the button as usual.
 */
export function updatePsCombo(
  state: PsComboState,
  button: string,
  pressed: boolean
): { state: PsComboState; events: ButtonEvent[] | null } {
  if (!COMBO_BUTTONS.has(button)) {
    return { state, events: null }
  }

  const held = new Set(state.held)
  if (pressed) held.add(button)
  else held.delete(button)

  if (!state.active && pressed && held.size === COMBO_BUTTONS.size) {
    // The first stick's press already went out; release both before pressing PS
    return {
      state: { held, active: true },
      events: [['l3', 'release'], ['r3', 'release'], ['ps', 'press']],
    }
  }

  if (state.active) {
    // While the combo is held, stick clicks belong to it; letting go of either releases PS
    const events: ButtonEvent[] = pressed ? [] : [['ps', 'release']]
    return { state: { held, active: pressed }, events }
  }

  return { state: { held, active: false }, events: null }
}
