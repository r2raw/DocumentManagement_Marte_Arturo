import { useEffect, useRef, useState } from 'react'
import { isCancel } from 'axios'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Check, CircleAlert, CloudUpload, FileAudio, FileImage, FileVideo, FolderOpen, Upload, X } from 'lucide-react'
import { uploadErrorMessage } from '../../lib/api'
import { uploadDocument } from './upload-api'
import { acceptedFiles, canPreview, formatSize, validateFile } from './upload-file'

type UploadState =
  | { status: 'idle' | 'cancelled' }
  | { status: 'uploading'; progress?: number }
  | { status: 'error'; message: string }

interface Receipt {
  id: string
  originalName: string
  size: number
  time: Date
}

export default function UploadWorkspace() {
  const [file, setFile] = useState<File>()
  const [preview, setPreview] = useState<string>()
  const [state, setState] = useState<UploadState>({ status: 'idle' })
  const [receipts, setReceipts] = useState<Receipt[]>([])
  const [dragging, setDragging] = useState(false)
  const input = useRef<HTMLInputElement>(null)
  const controller = useRef<AbortController | null>(null)
  const dragDepth = useRef(0)
  const queryClient = useQueryClient()
  const { mutateAsync } = useMutation({
    mutationFn: uploadDocument,
    retry: false,
    networkMode: 'always',
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ['documents'] }) },
  })
  const uploading = state.status === 'uploading'

  useEffect(() => {
    if (preview) return () => URL.revokeObjectURL(preview)
  }, [preview])

  useEffect(() => () => {
    const active = controller.current
    controller.current = null
    active?.abort()
  }, [])

  function select(files: FileList | null | undefined) {
    if (!files?.length || controller.current) return
    const selected = files[0]
    const message = files.length > 1 ? 'Choose one file at a time.' : validateFile(selected)
    setPreview(!message && canPreview(selected) ? URL.createObjectURL(selected) : undefined)
    setFile(message ? undefined : selected)
    setState(message ? { status: 'error', message } : { status: 'idle' })
  }

  async function upload() {
    if (!file || controller.current) return
    const request = new AbortController()
    controller.current = request
    setState({ status: 'uploading' })

    try {
      const result = await mutateAsync({
        file,
        signal: request.signal,
        onProgress: (progress) => {
          if (controller.current === request && !request.signal.aborted) {
            setState({ status: 'uploading', progress })
          }
        },
      })
      if (controller.current !== request) return
      setReceipts((current) => [{ id: result.id, originalName: file.name, size: file.size, time: new Date() }, ...current])
      setFile(undefined)
      setPreview(undefined)
      setState({ status: 'idle' })
    } catch (error) {
      if (controller.current !== request) return
      setState(isCancel(error) ? { status: 'cancelled' } : { status: 'error', message: uploadErrorMessage(error) })
    } finally {
      if (controller.current === request) controller.current = null
    }
  }

  const MediaIcon = file?.type.startsWith('audio/') ? FileAudio : file?.type.startsWith('video/') ? FileVideo : FileImage

  return (
    <>
      <section id="upload" className="panel" aria-labelledby="upload-heading">
        <header className="panel-heading">
          <span className="section-icon"><Upload size={19} /></span>
          <div><h2 id="upload-heading">Upload a file</h2><p>Add an image, video, or audio file to your workspace.</p></div>
        </header>
        <div className="panel-body">
          <div
            className={`dropzone${dragging ? ' dragging' : ''}`}
            onDragEnter={(event) => {
              event.preventDefault()
              if (event.dataTransfer.types.includes('Files') && !uploading) {
                dragDepth.current++
                setDragging(true)
              }
            }}
            onDragOver={(event) => {
              event.preventDefault()
              event.dataTransfer.dropEffect = uploading ? 'none' : 'copy'
            }}
            onDragLeave={() => {
              dragDepth.current = Math.max(0, dragDepth.current - 1)
              if (!dragDepth.current) setDragging(false)
            }}
            onDrop={(event) => {
              event.preventDefault()
              dragDepth.current = 0
              setDragging(false)
              select(event.dataTransfer.files)
            }}
          >
            <span className="drop-icon"><CloudUpload size={28} aria-hidden="true" /></span>
            <strong>Drag and drop your file here</strong>
            <p>Images, video, and audio up to 10 MiB</p>
            <input ref={input} hidden type="file" aria-label="Choose a file" accept={acceptedFiles} disabled={uploading}
              onChange={(event) => {
                select(event.currentTarget.files)
                event.currentTarget.value = ''
              }} />
            <button type="button" className="button secondary" disabled={uploading} onClick={() => input.current?.click()}>
              <FolderOpen size={16} /> Browse files
            </button>
          </div>
          {file && (
            <div className="selected">
              {preview ? <img className="thumbnail" src={preview} alt="" /> : <span className="section-icon"><MediaIcon size={20} /></span>}
              <div className="file-description"><strong>{file.name}</strong><small>{formatSize(file.size)} · {file.type}</small></div>
              {!uploading && <button className="icon-button" aria-label="Remove selected file" onClick={() => {
                setFile(undefined)
                setPreview(undefined)
                setState({ status: 'idle' })
              }}><X size={18} /></button>}
            </div>
          )}
          {state.status === 'error' && <p className="feedback error" role="alert"><CircleAlert size={18} />{state.message}</p>}
          <div role="status" className="status">
            {state.status === 'cancelled' && <p className="feedback">Upload cancelled. The file is ready to retry.</p>}
            {state.status === 'uploading' && (
              <div className="progress">
                <span>{state.progress === 1 ? 'Waiting for confirmation…' : 'Uploading…'}</span>
                <progress aria-label="Upload progress" max={1} value={state.progress} />
              </div>
            )}
            {state.status === 'idle' && !file && receipts[0] && <p className="feedback success"><Check size={18} /> Upload complete</p>}
          </div>
        </div>
        <footer className="panel-footer">
          <span>One file per upload</span>
          {uploading
            ? <button className="button secondary" onClick={() => controller.current?.abort()}>Cancel upload</button>
            : <button className="button primary" disabled={!file} onClick={() => void upload()}>
                <Upload size={16} /> {file && (state.status === 'error' || state.status === 'cancelled') ? 'Retry upload' : 'Upload file'}
              </button>}
        </footer>
      </section>
      <section id="activity" className="panel" aria-labelledby="activity-heading">
        <header className="panel-heading">
          <div><h2 id="activity-heading">Session uploads</h2><p>Files confirmed during this visit.</p></div>
        </header>
        {receipts.length === 0
          ? <div className="empty"><FolderOpen size={21} /><p>No uploads yet</p></div>
          : <ul className="receipts">
              {receipts.map((receipt) => (
                <li key={receipt.id}>
                  <span className="section-icon"><Check size={17} /></span>
                  <div className="file-description">
                    <strong>{receipt.originalName}</strong>
                    <small>Original filename · {formatSize(receipt.size)}</small>
                    <small>Document ID {receipt.id}</small>
                  </div>
                  <time dateTime={receipt.time.toISOString()}>{receipt.time.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })}</time>
                </li>
              ))}
            </ul>}
      </section>
    </>
  )
}
