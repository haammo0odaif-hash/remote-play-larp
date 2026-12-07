import { useState } from 'react'
import { Card, CardContent } from '@/components/ui/card'
import { loadOnScreenControlsEnabled, saveOnScreenControlsEnabled } from '@/utils/controller-overlay'

export default function OnScreenControlsToggle() {
  const [enabled, setEnabled] = useState(loadOnScreenControlsEnabled)

  const toggle = () => {
    const next = !enabled
    saveOnScreenControlsEnabled(next)
    setEnabled(next)
  }

  return (
    <Card className="bg-white dark:bg-gray-900 border-gray-200 dark:border-gray-800">
      <CardContent className="flex items-center justify-between gap-4 p-4">
        <div>
          <p className="text-sm font-medium text-gray-900 dark:text-white">On-screen controls</p>
          <p className="text-xs text-gray-600 dark:text-gray-400">
            Touch buttons and sticks over the stream on phones and iPads
          </p>
        </div>
        <button
          type="button"
          role="switch"
          aria-checked={enabled}
          aria-label="On-screen controls"
          onClick={toggle}
          className={`relative h-7 w-12 flex-shrink-0 rounded-full transition-colors ${
            enabled ? 'bg-blue-600' : 'bg-gray-300 dark:bg-gray-700'
          }`}
        >
          <span
            className={`absolute top-0.5 left-0.5 h-6 w-6 rounded-full bg-white shadow transition-transform ${
              enabled ? 'translate-x-5' : ''
            }`}
          />
        </button>
      </CardContent>
    </Card>
  )
}
