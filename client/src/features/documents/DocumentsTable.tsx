import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Archive, ArrowDown, ArrowUp, ArrowUpDown, Files, Search } from 'lucide-react'
import { api } from '../../lib/api'
import DocumentPreview from './DocumentPreview'
import './documents-table.css'
import DocumentDownloadLink from './DocumentDownloadLink'

type SortField = 'fileName' | 'fileSize' | 'createdAtUtc' | 'archivedAtUtc'

interface DocumentPage {
  items: {
    id: string
    fileName: string
    fileSize: number
    mimeType: string
    createdAtUtc: string
    archivedAtUtc?: string | null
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

export default function DocumentsTable({ archived = false }: { archived?: boolean }) {
  const [draft, setDraft] = useState('')
  const [search, setSearch] = useState('')
  const [take, setTake] = useState(10)
  const [page, setPage] = useState(0)
  const [preview, setPreview] = useState<Pick<DocumentPage['items'][number], 'id' | 'fileName' | 'mimeType'> | null>(null)
  const dateField = archived ? 'archivedAtUtc' : 'createdAtUtc'
  const action = archived ? 'Restore' : 'Delete'
  const [sort, setSort] = useState<{ field: SortField; descending: boolean }>({
    field: dateField,
    descending: true,
  })
  const skip = page * take
  const title = archived ? 'Archived files' : 'Documents'
  const Icon = archived ? Archive : Files
  const endpoint = archived ? '/documents/archive' : '/documents'
  const params = { search: search || undefined, take, skip, sortBy: sort.field, sortDesc: sort.descending }
  const documents = useQuery({
    queryKey: ['documents', endpoint, params],
    queryFn: async ({ signal }) => {
      const { data } = await api.get<DocumentPage>(endpoint, { params, signal })
      return data
    },
    retry: false,
  })
  const total = documents.data?.totalCount ?? 0
  const items = documents.data?.items ?? []
  const pageCount = Math.max(1, Math.ceil(total / take))
  const queryClient = useQueryClient()
  const mutation = useMutation({
    mutationFn: async (id: string) => {
      const path = `/documents/${encodeURIComponent(id)}`
      if (archived) await api.post(`${path}/restore`)
      else await api.delete(path)
    },
    onSuccess: async () => {
      if (page > 0 && items.length === 1) {
        setPage((current) => current === page ? current - 1 : current)
      }
      await queryClient.invalidateQueries({ queryKey: ['documents'] })
    },
  })

  function sortHeader(field: SortField, label: string) {
    const active = sort.field === field
    const Icon = active ? (sort.descending ? ArrowDown : ArrowUp) : ArrowUpDown
    return (
      <th scope="col" aria-sort={active ? (sort.descending ? 'descending' : 'ascending') : undefined}>
        <button type="button" onClick={() => {
          setSort({ field, descending: active ? !sort.descending : field === dateField })
          setPage(0)
        }}>{label}<Icon size={15} aria-hidden="true" /></button>
      </th>
    )
  }

  return (
    <section id="documents" className="panel" aria-labelledby="documents-heading">
      <header className="panel-heading">
        <span className="section-icon"><Icon size={20} aria-hidden="true" /></span>
        <h2 id="documents-heading">{title}</h2>
      </header>
      {mutation.isError && <p className="feedback error documents-tools" role="alert">
        Could not {action.toLowerCase()} the document. Try again.
      </p>}
      <div className="documents-tools">
        <form role="search" aria-label={title} onSubmit={(event) => {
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
      <div className="documents-scroll" tabIndex={0} role="region" aria-label={`${title} table`}>
        <table aria-labelledby="documents-heading" aria-busy={documents.isFetching}>
          <thead><tr>
            {sortHeader('fileName', 'File name')}
            <th scope="col">File type</th>
            {sortHeader('fileSize', 'Size')}
            {sortHeader(dateField, archived ? 'Archived' : 'Created')}
            <th scope="col">Actions</th>
          </tr></thead>
          <tbody>
            {items.map((item) => {
              const date = item[dateField]
              return (
              <tr key={item.id}>
                <td>{item.fileName}</td>
                <td>{item.mimeType}</td>
                <td>{formatSize(item.fileSize)}</td>
                <td>{date ? <time dateTime={date}>{dateFormat.format(new Date(date))}</time> : 'Unknown'}</td>
                <td>
                  <div className="documents-actions">
                    {!archived && <>
                      <button type="button" className="button secondary" aria-label={`View ${item.fileName}`}
                        onClick={() => setPreview(item)}>View</button>
                      <DocumentDownloadLink id={item.id} fileName={item.fileName} />
                    </>}
                    <button type="button" className="button secondary" aria-label={`${action} ${item.fileName}`}
                      disabled={mutation.isPending} onClick={() => {
                        if (archived || window.confirm(`Move "${item.fileName}" to Archive?`)) mutation.mutate(item.id)
                      }}>{mutation.isPending && mutation.variables === item.id
                        ? (archived ? 'Restoring…' : 'Deleting…') : action}</button>
                  </div>
                </td>
              </tr>
              )
            })}
            {items.length === 0 && (
              <tr><td colSpan={5} className="documents-state">
                {documents.isError ? (
                  <div role="alert">Could not load documents. <button className="button secondary" type="button"
                    onClick={() => void documents.refetch()}>Retry</button></div>
                ) : (
                  <span role="status">{documents.isPending ? 'Loading documents…' : search
                    ? 'No documents match your search.'
                    : archived && total === 0 ? 'No archived files yet.' : 'No documents on this page.'}</span>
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
        <nav aria-label={`${title} pagination`}>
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
