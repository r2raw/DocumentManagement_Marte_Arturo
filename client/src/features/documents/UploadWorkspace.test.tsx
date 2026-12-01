// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { CanceledError } from 'axios'
import { afterEach, expect, test, vi } from 'vitest'
import UploadWorkspace from './UploadWorkspace'
import { uploadDocument } from './upload-api'
import { MAX_FILE_SIZE, formatSize, validateFile } from './upload-file'

vi.mock('./upload-api', () => ({ uploadDocument: vi.fn() }))

afterEach(() => {
  cleanup()
  vi.resetAllMocks()
})

function setup() {
  const user = userEvent.setup()
  const client = new QueryClient()
  render(<QueryClientProvider client={client}><UploadWorkspace /></QueryClientProvider>)
  return user
}

const audio = new File(['audio'], 'sample.mp3', { type: 'audio/mpeg' })

test('checks the MIME whitelist, filename length, empty files, and the size boundary', () => {
  expect(validateFile(new File([], 'empty.mp3', { type: 'audio/mpeg' }))).toMatch(/empty/)
  expect(validateFile(new File(['pdf'], 'doc.pdf', { type: 'application/pdf' }))).toMatch(/unsupported/)
  expect(validateFile(new File(['audio'], 'a'.repeat(256), { type: 'audio/mpeg' }))).toMatch(/255/)
  expect(validateFile(new File([new Uint8Array(MAX_FILE_SIZE)], 'limit.mp3', { type: 'audio/mpeg' }))).toBeUndefined()
  expect(validateFile(new File([new Uint8Array(MAX_FILE_SIZE + 1)], 'large.mp3', { type: 'audio/mpeg' }))).toMatch(/10 MiB/)
  expect(formatSize(MAX_FILE_SIZE)).toBe('10 MiB')
})

test('shows an empty session and rejects an unsupported drop', () => {
  setup()
  expect(screen.getByText('No uploads yet')).toBeTruthy()
  fireEvent.drop(screen.getByText(/drag and drop/i), {
    dataTransfer: { files: [new File(['data'], 'notes.txt', { type: 'text/plain' })] },
  })
  expect(screen.getByRole('alert').textContent).toMatch(/unsupported/)
  expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Upload file' }).disabled).toBe(true)
})

test('selects a file, reports progress, cancels, and retries to confirmation', async () => {
  vi.mocked(uploadDocument)
    .mockImplementationOnce(({ signal, onProgress }) => new Promise((_resolve, reject) => {
      signal.addEventListener('abort', () => reject(new CanceledError()), { once: true })
      onProgress(0.5)
    }))
    .mockResolvedValueOnce({ id: 'b2c9ca8b-d4e3-43eb-8128-8f55d1a6b365' })
  const user = setup()
  await user.upload(screen.getByLabelText('Choose a file'), audio)
  await user.click(screen.getByRole('button', { name: 'Upload file' }))
  await waitFor(() => expect(screen.getByRole<HTMLProgressElement>('progressbar').value).toBe(0.5))
  await user.click(screen.getByRole('button', { name: 'Cancel upload' }))
  expect(await screen.findByText(/upload cancelled/i)).toBeTruthy()
  await user.click(screen.getByRole('button', { name: 'Retry upload' }))
  expect(await screen.findByText('Upload complete')).toBeTruthy()
  expect(screen.getByText('sample.mp3')).toBeTruthy()
  expect(screen.getByText(/Document ID b2c9/)).toBeTruthy()
})

test('keeps a failed file available for manual retry and hides raw errors', async () => {
  vi.mocked(uploadDocument).mockRejectedValueOnce(new Error('private storage details'))
  const user = setup()
  await user.upload(screen.getByLabelText('Choose a file'), audio)
  await user.click(screen.getByRole('button', { name: 'Upload file' }))
  expect((await screen.findByRole('alert')).textContent).toMatch(/could not be confirmed/)
  expect(screen.queryByText(/private storage details/)).toBeNull()
  expect(screen.getByRole('button', { name: 'Retry upload' })).toBeTruthy()
})
