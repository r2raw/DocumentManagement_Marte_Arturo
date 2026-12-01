// @vitest-environment jsdom

import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, expect, it, vi } from 'vitest'
import { api } from '../../lib/api'
import DocumentsTable from './DocumentsTable'

// jsdom exposes the dialog element without the native modal methods.
if (typeof HTMLDialogElement.prototype.showModal !== 'function') {
  Object.defineProperties(HTMLDialogElement.prototype, {
    showModal: {
      value(this: HTMLDialogElement) { this.open = true },
    },
    close: {
      value(this: HTMLDialogElement) {
        this.open = false
        this.dispatchEvent(new Event('close'))
      },
    },
  })
}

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
    expect(get).toHaveBeenLastCalledWith('/documents', expect.objectContaining({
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

it.each([
  ['image/png', 'IMG'],
  ['video/mp4', 'VIDEO'],
  ['audio/mpeg', 'AUDIO'],
])('previews %s and links to the download endpoint from the table and modal', async (mimeType, tagName) => {
  const fileName = 'sample'
  const id = 'e9ec679b-dc8e-41ab-8201-73c69a83602d'
  const get = vi.spyOn(api, 'get')
    .mockResolvedValueOnce({ data: {
      items: [{ id, fileName, fileSize: 1024, mimeType, createdAtUtc: '2026-12-02T01:00:00Z' }],
      totalCount: 1,
    } })
  const user = userEvent.setup()
  render(<QueryClientProvider client={new QueryClient()}><DocumentsTable /></QueryClientProvider>)

  const view = await screen.findByRole('button', { name: 'View sample' })
  const downloadUrl = api.getUri({ url: `/documents/${id}/download` })
  expect(screen.getByRole('link', { name: 'Download sample' }).getAttribute('href')).toBe(downloadUrl)
  await user.click(view)

  const modal = screen.getByRole('dialog', { name: fileName })
  const dialog = within(modal)
  const media = tagName === 'IMG'
    ? await dialog.findByRole('img', { name: fileName })
    : await dialog.findByLabelText(fileName)
  expect(media.tagName).toBe(tagName)
  expect(media.getAttribute('src')).toBe(api.getUri({ url: `/documents/${id}` }))
  expect(get).toHaveBeenCalledTimes(1)
  expect(dialog.getByRole('link', { name: 'Download sample' }).getAttribute('href')).toBe(downloadUrl)

  fireEvent.error(media)
  expect(dialog.getByRole('alert').textContent).toContain('could not be previewed')
  await user.click(dialog.getByRole('button', { name: 'Close' }))
  await waitFor(() => expect(modal.isConnected).toBe(false))
})
