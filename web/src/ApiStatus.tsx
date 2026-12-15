import { useEffect, useState } from 'react'

type Status = 'checking' | 'up' | 'down'

const labels: Record<Status, string> = {
  checking: 'Api: проверяю…',
  up: 'Api: работает',
  down: 'Api: недоступен',
}

// Checks again every few seconds, so starting the Api later shows up without a reload.
const recheckEveryMs = 10_000

export function ApiStatus() {
  const [status, setStatus] = useState<Status>('checking')

  useEffect(() => {
    const controller = new AbortController()
    const check = () =>
      fetch('/health', { signal: controller.signal })
        .then((response) => setStatus(response.ok ? 'up' : 'down'))
        .catch(() => {
          if (!controller.signal.aborted) {
            setStatus('down')
          }
        })

    check()
    const timer = setInterval(check, recheckEveryMs)
    return () => {
      clearInterval(timer)
      controller.abort()
    }
  }, [])

  return (
    <p className={`api-status ${status}`} role="status">
      {labels[status]}
    </p>
  )
}
