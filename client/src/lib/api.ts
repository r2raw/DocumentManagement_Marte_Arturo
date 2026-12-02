import axios from 'axios'

export const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || '/api',
})

function validationMessage(data: unknown): string {
  if (typeof data === 'object' && data !== null && 'errors' in data) {
    const errors = data.errors
    if (typeof errors === 'object' && errors !== null) {
      const fields = Object.keys(errors).map((field) => field.toLowerCase())
      if (fields.includes('filesize')) return 'Choose a nonempty file up to 10 MiB.'
      if (fields.includes('contenttype')) return 'Choose a supported image, video, or audio file.'
      if (fields.includes('originalfilename')) return 'Use a file name between 1 and 255 characters.'
    }
  }

  return 'The API rejected this file. Check its name, size, and format.'
}

export function uploadErrorMessage(error: unknown): string {
  if (!axios.isAxiosError(error)) return 'The upload could not be confirmed. Try again.'
  if (!error.response) return 'The API could not be reached. Check your connection and try again.'

  switch (error.response.status) {
    case 400:
    case 422: return validationMessage(error.response.data)
    case 401: return 'The API requires sign-in.'
    case 403: return 'You do not have permission to upload files.'
    case 409: return 'The upload conflicts with an existing document. Try again.'
    case 413: return 'The file exceeds the server upload limit.'
    case 415: return 'The API does not accept this file format.'
    case 507: return 'Document storage is full. Contact your administrator.'
    default: return 'The API could not confirm the upload. Try again later.'
  }
}
