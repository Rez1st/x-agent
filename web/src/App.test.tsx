import { render, screen } from '@testing-library/react'
import { expect, test, vi } from 'vitest'
import App from './App.tsx'

test('page shows the office title', () => {
  vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})))

  render(<App />)

  expect(screen.getByRole('heading', { name: 'X-Agent · офис агентов' })).toBeDefined()
})
