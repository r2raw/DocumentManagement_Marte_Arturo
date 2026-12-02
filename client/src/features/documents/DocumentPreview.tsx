import { useEffect, useId, useRef, useState } from 'react'
import { api } from '../../lib/api'
import DocumentDownloadLink from './DocumentDownloadLink'

interface DocumentPreviewProps {
  id: string
  fileName: string
  mimeType: string
  onClose: () => void
}

export default function DocumentPreview({ id, fileName, mimeType, onClose }: DocumentPreviewProps) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [mediaError, setMediaError] = useState(false)
  const source = api.getUri({ url: `/documents/${encodeURIComponent(id)}` })

  useEffect(() => {
    const modal = dialog.current
    if (modal && !modal.open) modal.showModal()
  }, [])

  const handleMediaError = () => setMediaError(true)

  let preview
  if (mediaError) {
    preview = <p role="alert">This file could not be previewed. Your browser may not support its format.</p>
  } else if (mimeType.startsWith('image/')) {
    preview = <img src={source} alt={fileName} onError={handleMediaError} />
  } else if (mimeType.startsWith('video/')) {
    preview = <video src={source} aria-label={fileName} controls playsInline preload="metadata" onError={handleMediaError} />
  } else if (mimeType.startsWith('audio/')) {
    preview = <audio src={source} aria-label={fileName} controls preload="metadata" onError={handleMediaError} />
  } else {
    preview = <p role="status">Preview is unavailable for this file type.</p>
  }

  return (
    <dialog ref={dialog} className="document-preview" aria-labelledby={titleId} onClose={onClose}>
      <header className="panel-heading">
        <div>
          <h2 id={titleId}>{fileName}</h2>
          {mimeType && <p>{mimeType}</p>}
        </div>
      </header>
      <div className="document-preview-media">{preview}</div>
      <footer className="panel-footer">
        <DocumentDownloadLink id={id} fileName={fileName} />
        <button type="button" className="button secondary" onClick={() => dialog.current?.close()}>Close</button>
      </footer>
    </dialog>
  )
}
