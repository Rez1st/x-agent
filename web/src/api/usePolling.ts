import { useEffect, useState } from 'react'

export interface Polled<T> {
  // null until the first answer arrives; kept when a later request fails.
  data: T | null
  failed: boolean
  // When the shown data arrived. Relative times count from it, so they stop growing while the Api is down.
  receivedAt: Date | null
}

// Polling until the live feed (SignalR) arrives in E3.5. The next request waits for the previous
// answer, so slow answers cannot overlap or arrive out of order; a request that hangs counts as a failure.
export function usePolling<T>(url: string, parse: (body: unknown) => T, refreshMs: number, timeoutMs = 4_000): Polled<T> {
  const [polled, setPolled] = useState<Polled<T>>({ data: null, failed: false, receivedAt: null })

  useEffect(() => {
    const unmount = new AbortController()
    let next: ReturnType<typeof setTimeout> | undefined

    const load = async () => {
      const request = new AbortController()
      const abort = () => request.abort()
      unmount.signal.addEventListener('abort', abort)
      const timeout = setTimeout(abort, timeoutMs)
      try {
        const response = await fetch(url, { signal: request.signal })
        if (!response.ok) throw new Error(`Api answered ${response.status}`)
        const data = parse(await response.json())
        setPolled({ data, failed: false, receivedAt: new Date() })
      } catch {
        if (!unmount.signal.aborted) {
          setPolled((previous) => ({ ...previous, failed: true }))
        }
      } finally {
        clearTimeout(timeout)
        unmount.signal.removeEventListener('abort', abort)
      }

      if (!unmount.signal.aborted) {
        next = setTimeout(load, refreshMs)
      }
    }

    void load()
    return () => {
      clearTimeout(next)
      unmount.abort()
    }
  }, [url, parse, refreshMs, timeoutMs])

  return polled
}
