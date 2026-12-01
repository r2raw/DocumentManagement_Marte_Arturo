import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { ArrowDown, ArrowUp, ArrowUpDown, Files, Search } from 'lucide-react'
import { api } from '../../lib/api'
import DocumentPreview from './DocumentPreview'
import './documents-table.css'
import DocumentDownloadLink from './DocumentDownloadLink'

type SortField = 'fileName' | 'fileSize' | 'createdAtUtc'

interface DocumentPage {
  items: {
    id: string
    fileName: string
    fileSize: number
    mimeType: string
    createdAtUtc: string
  }[]
  totalCount: number
}

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })
const numberFormat = new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 })
const pageSizes = [10, 50, 100]

function formatSize(bytes: number) {
  if (bytes >= 1024 ** 2) return `${numberFormat.format(bytes / 1024 ** 2)} MiB`
  if (bytes >= 1024) return `${numberFormat.format(bytes / 1024)} KiB`
  return `${numberFormat.format(bytes)} B`
}

export default function DocumentsTable() {
  const [draft, setDraft] = useState('')
  const [search, setSearch] = useState('')
  const [take, setTake] = useState(10)
  const [page, setPage] = useState(0)
  const [preview, setPreview] = useState<Pick<DocumentPage['items'][number], 'id' | 'fileName' | 'mimeType'> | null>(null)
  const [sort, setSort] = useState<{ field: SortField; descending: boolean }>({
    field: 'createdAtUtc',
    descending: true,
  })
  const skip = page * take
  const params = { search: search || undefined, take, skip, sortBy: sort.field, sortDesc: sort.descending }
  const documents = useQuery({
    queryKey: ['documents', params],
    queryFn: async ({ signal }) => {
      const { data } = await api.get<DocumentPage>('/documents', { params, signal })
      return data
    },
    retry: false,
  })
  const total = documents.data?.totalCount ?? 0
  const items = documents.data?.items ?? []
  const pageCount = Math.max(1, Math.ceil(total / take))

  function sortHeader(field: SortField, label: string) {
    const active = sort.field === field
    const Icon = active ? (sort.descending ? ArrowDown : ArrowUp) : ArrowUpDown
    return (
      <th scope="col" aria-sort={active ? (sort.descending ? 'descending' : 'ascending') : undefined}>
        <button type="button" onClick={() => {
          setSort({ field, descending: active ? !sort.descending : field === 'createdAtUtc' })
          setPage(0)
        }}>{label}<Icon size={15} aria-hidden="true" /></button>
      </th>
    )
  }

  return (
    <section id="documents" className="panel" aria-labelledby="documents-heading">
      <header className="panel-heading">
        <span className="section-icon"><Files size={20} aria-hidden="true" /></span>
        <h2 id="documents-heading">Documents</h2>
      </header>
      <div className="documents-tools">
        <form role="search" aria-label="Documents" onSubmit={(event) => {
          event.preventDefault()
          setSearch(draft.trim())
          setPage(0)
        }}>
          <label className="documents-search">
            <Search size={17} aria-hidden="true" />
            <input aria-label="Search by file name" type="search" placeholder="Search by file name"
              value={draft} onChange={(event) => setDraft(event.target.value)} />
          </label>
          <button className="button secondary" type="submit">Search</button>
          {search && <button className="button secondary" type="button" onClick={() => {
            setDraft('')
            setSearch('')
            setPage(0)
          }}>Clear</button>}
        </form>
        <label className="documents-page-size">Rows per page <select value={take} onChange={(event) => {
          setTake(Number(event.target.value))
          setPage(0)
        }}>{pageSizes.map((size) => <option key={size}>{size}</option>)}</select></label>
      </div>
      <div className="documents-scroll" tabIndex={0} role="region" aria-label="Documents table">
        <table aria-labelledby="documents-heading" aria-busy={documents.isFetching}>
          <thead><tr>
            {sortHeader('fileName', 'File name')}
            <th scope="col">File type</th>
            {sortHeader('fileSize', 'Size')}
            {sortHeader('createdAtUtc', 'Created')}
            <th scope="col">Actions</th>
          </tr></thead>
          <tbody>
            {items.map((item) => (
              <tr key={item.id}>
                <td>{item.fileName}</td>
                <td>{item.mimeType}</td>
                <td>{formatSize(item.fileSize)}</td>
                <td><time dateTime={item.createdAtUtc}>{dateFormat.format(new Date(item.createdAtUtc))}</time></td>
                <td>
                  <div className="documents-actions">
                    <button type="button" className="button secondary" aria-label={`View ${item.fileName}`}
                      onClick={() => setPreview(item)}>View</button>
                    <DocumentDownloadLink id={item.id} fileName={item.fileName} />
                  </div>
                </td>
              </tr>
            ))}
            {items.length === 0 && (
              <tr><td colSpan={5} className="documents-state">
                {documents.isError ? (
                  <div role="alert">Could not load documents. <button className="button secondary" type="button"
                    onClick={() => void documents.refetch()}>Retry</button></div>
                ) : (
                  <span role="status">{documents.isPending ? 'Loading documents…' : search
                    ? 'No documents match your search.' : 'No documents on this page.'}</span>
                )}
              </td></tr>
            )}
          </tbody>
        </table>
      </div>
      <footer className="panel-footer documents-pagination">
        <span aria-live="polite">{documents.data && (items.length
          ? `${skip + 1}–${skip + items.length} of ${total}`
          : `${total} documents`)}</span>
        <nav aria-label="Documents pagination">
          <button className="button secondary" type="button" disabled={page === 0 || documents.isFetching}
            onClick={() => setPage(page - 1)}>Previous</button>
          <span>{documents.data ? `Page ${page + 1} of ${pageCount}` : `Page ${page + 1}`}</span>
          <button className="button secondary" type="button" disabled={page + 1 >= pageCount || documents.isFetching}
            onClick={() => setPage(page + 1)}>Next</button>
        </nav>
      </footer>
      {preview && <DocumentPreview key={preview.id} {...preview} onClose={() => setPreview(null)} />}
    </section>
  )
}
