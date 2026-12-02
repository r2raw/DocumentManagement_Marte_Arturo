export const MAX_FILE_SIZE = 10 * 1024 * 1024

const mediaTypes = [
  'image/jpeg', 'image/png', 'image/gif', 'image/webp', 'image/bmp',
  'image/tiff', 'image/svg+xml', 'image/heic', 'image/avif',
  'video/mp4', 'video/webm', 'video/x-msvideo', 'video/quicktime',
  'video/mpeg', 'video/x-matroska', 'video/x-ms-wmv',
  'audio/mpeg', 'audio/wav', 'audio/aac', 'audio/ogg', 'audio/flac',
  'audio/mp4', 'audio/webm',
]

export const acceptedFiles = mediaTypes.join(',')

export function validateFile(file: File): string | undefined {
  if (!file.size) return 'This file is empty. Choose a file with content.'
  if (file.size > MAX_FILE_SIZE) return 'This file exceeds the 10 MiB upload limit.'
  if (!file.name.trim() || file.name.length > 255) return 'Use a file name between 1 and 255 characters.'
  if (!mediaTypes.includes(file.type.trim().toLowerCase())) {
    return 'This file type is unsupported or could not be identified. Choose a supported image, video, or audio file.'
  }
}

export function formatSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  const unit = bytes < 1024 * 1024 ? 'KiB' : 'MiB'
  const divisor = unit === 'KiB' ? 1024 : 1024 * 1024
  return `${new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 }).format(bytes / divisor)} ${unit}`
}

export function canPreview(file: File): boolean {
  return ['image/jpeg', 'image/png', 'image/gif', 'image/webp', 'image/bmp', 'image/avif'].includes(file.type)
}
