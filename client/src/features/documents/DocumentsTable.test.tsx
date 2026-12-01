// @vitest-environment jsdom

import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, expect, it, vi } from 'vitest'
import { api } from '../../lib/api'
import DocumentsTable from './DocumentsTable'

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
})

it('requests server pages, toggles sort direction, and resets the offset for a search or page-size change', async () => {
  const get = vi.spyOn(api, 'get').mockResolvedValue({
    data: {
      items: [{ id: '1', fileName: 'report.png', fileSize: 1024, mimeType: 'image/png', createdAtUtc: '2026-12-02T01:00:00Z' }],
      totalCount: 110,
    },
  })
  const user = userEvent.setup()
  render(<QueryClientProvider client={new QueryClient()}><DocumentsTable /></QueryClientProvider>)
  const expectRequest = (params: Record<string, unknown>) => waitFor(() =>
    expect(get).toHaveBeenLastCalledWith('/documents/documents', expect.objectContaining({
      params: expect.objectContaining(params),
    })),
  )

  await screen.findByText('report.png')
  await expectRequest({ take: 10, skip: 0, sortBy: 'createdAtUtc', sortDesc: true })
  await user.click(screen.getByRole('button', { name: 'Next' }))
  await expectRequest({ skip: 10 })
  await user.click(screen.getByRole('button', { name: 'File name' }))
  await expectRequest({ skip: 0, sortBy: 'fileName', sortDesc: false })
  await user.click(screen.getByRole('button', { name: 'File name' }))
  await expectRequest({ sortBy: 'fileName', sortDesc: true })
  await screen.findByText('report.png')
  await user.click(screen.getByRole('button', { name: 'Next' }))
  await expectRequest({ skip: 10 })
  await user.type(screen.getByRole('searchbox'), '  report  {enter}')
  await expectRequest({ search: 'report', skip: 0 })
  await screen.findByText('report.png')
  await user.click(screen.getByRole('button', { name: 'Next' }))
  await expectRequest({ search: 'report', skip: 10 })
  await user.selectOptions(screen.getByRole('combobox', { name: 'Rows per page' }), '50')
  await expectRequest({ search: 'report', take: 50, skip: 0 })
})
