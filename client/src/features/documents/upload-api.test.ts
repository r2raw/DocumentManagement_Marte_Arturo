import { AxiosError, AxiosHeaders } from 'axios'
import { afterEach, expect, test, vi } from 'vitest'
import { api, uploadErrorMessage } from '../../lib/api'
import { uploadDocument } from './upload-api'

const originalAdapter = api.defaults.adapter
afterEach(() => {
  api.defaults.adapter = originalAdapter
})

test('sends the original File in the multipart field and reads the created ID', async () => {
  const file = new File(['image'], 'example.png', { type: 'image/png' })
  const signal = new AbortController().signal
  const onProgress = vi.fn()
  api.defaults.adapter = async (config) => {
    expect(config.method).toBe('post')
    expect(config.url).toBe('/documents/upload')
    expect(config.signal).toBe(signal)
    expect(config.data).toBeInstanceOf(FormData)
    expect(config.data.get('file')).toBe(file)
    config.onUploadProgress?.({ loaded: 5, total: 10, progress: 0.5, bytes: 5, lengthComputable: true })
    return { config, headers: {}, status: 201, statusText: 'Created', data: { id: 'created-id' } }
  }
  await expect(uploadDocument({ file, signal, onProgress })).resolves.toEqual({ id: 'created-id' })
  expect(onProgress).toHaveBeenCalledWith(0.5)
})

test('uses known validation fields and hides raw framework error details', () => {
  const error = new AxiosError('internal error', undefined, undefined, undefined, {
    config: { headers: new AxiosHeaders() },
    headers: {},
    status: 400,
    statusText: 'Bad Request',
    data: { errors: { ContentType: ['private storage detail'] } },
  })
  expect(uploadErrorMessage(error)).toBe('Choose a supported image, video, or audio file.')
})
