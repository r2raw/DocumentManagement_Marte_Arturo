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

it.each([
  { archived: false, endpoint: '/documents' },
  { archived: true, endpoint: '/documents/archive' },
])('requests pages, toggles sorting, and resets the offset for $endpoint', async ({ archived, endpoint }) => {
  const get = vi.spyOn(api, 'get').mockResolvedValue({
    data: {
      items: [{ id: '1', fileName: 'report.png', fileSize: 1024, mimeType: 'image/png', createdAtUtc: '2026-12-02T01:00:00Z' }],
      totalCount: 110,
    },
  })
  const user = userEvent.setup()
  render(<QueryClientProvider client={new QueryClient()}><DocumentsTable archived={archived} /></QueryClientProvider>)
  const expectRequest = (params: Record<string, unknown>) => waitFor(() =>
    expect(get).toHaveBeenLastCalledWith(endpoint, expect.objectContaining({
      params: expect.objectContaining(params),
    })),
  )

  await screen.findByText('report.png')
  if (archived) expect(screen.queryByRole('button', { name: 'Delete report.png' })).toBeNull()
  await expectRequest({ take: 10, skip: 0, sortBy: archived ? 'archivedAtUtc' : 'createdAtUtc', sortDesc: true })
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

it('restores an archived document and displays its archive timestamp', async () => {
  const id = 'e9ec679b-dc8e-41ab-8201-73c69a83602d'
  const archivedAtUtc = '2026-12-03T01:00:00Z'
  vi.spyOn(api, 'get')
    .mockResolvedValueOnce({ data: {
      items: [{ id, fileName: 'report.png', fileSize: 1024, mimeType: 'image/png', createdAtUtc: '2026-12-02T01:00:00Z', archivedAtUtc }],
      totalCount: 1,
    } })
    .mockResolvedValue({ data: { items: [], totalCount: 0 } })
  const restore = vi.spyOn(api, 'post').mockResolvedValue({ status: 204 })
  const user = userEvent.setup()
  const { container } = render(<QueryClientProvider client={new QueryClient()}><DocumentsTable archived /></QueryClientProvider>)

  const button = await screen.findByRole('button', { name: 'Restore report.png' })
  expect(screen.getByRole('button', { name: 'Archived' })).toBeTruthy()
  expect(container.querySelector('time')?.dateTime).toBe(archivedAtUtc)
  await user.click(button)
  expect(restore).toHaveBeenCalledExactlyOnceWith(`/documents/${id}/restore`)
  await screen.findByText('No archived files yet.')
})

it('archives an active document only after confirmation and refreshes the list', async () => {
  const id = 'e9ec679b-dc8e-41ab-8201-73c69a83602d'
  const fileName = 'report.png'
  vi.spyOn(api, 'get')
    .mockResolvedValueOnce({ data: {
      items: [{ id, fileName, fileSize: 1024, mimeType: 'image/png', createdAtUtc: '2026-12-02T01:00:00Z' }],
      totalCount: 1,
    } })
    .mockResolvedValue({ data: { items: [], totalCount: 0 } })
  const remove = vi.spyOn(api, 'delete').mockResolvedValue({ data: { id } })
  vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true)
  const user = userEvent.setup()
  render(<QueryClientProvider client={new QueryClient()}><DocumentsTable /></QueryClientProvider>)

  const button = await screen.findByRole('button', { name: `Delete ${fileName}` })
  await user.click(button)
  expect(remove).not.toHaveBeenCalled()
  await user.click(button)
  expect(remove).toHaveBeenCalledExactlyOnceWith(`/documents/${id}`)
  await waitFor(() => expect(screen.queryByText(fileName)).toBeNull())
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
