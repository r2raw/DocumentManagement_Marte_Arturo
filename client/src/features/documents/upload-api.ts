import { api } from '../../lib/api'

interface UploadDocumentResult {
  id: string
}

interface UploadRequest {
  file: File
  signal: AbortSignal
  onProgress: (ratio: number | undefined) => void
}

export async function uploadDocument({ file, signal, onProgress }: UploadRequest): Promise<UploadDocumentResult> {
  const form = new FormData()
  form.append('file', file)

  const response = await api.post<UploadDocumentResult>('/documents/upload', form, {
    signal,
    onUploadProgress: ({ progress }) => onProgress(progress),
  })

  if (response.status !== 201 || typeof response.data?.id !== 'string' || !response.data.id) {
    throw new Error('Unexpected upload response')
  }

  return response.data
}
