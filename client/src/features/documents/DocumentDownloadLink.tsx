import { api } from '../../lib/api'

export default function DocumentDownloadLink({ id, fileName }: { id: string; fileName: string }) {
  const href = api.getUri({ url: `/documents/${encodeURIComponent(id)}/download` })

  return <a className="button secondary" href={href} aria-label={`Download ${fileName}`}>Download</a>
}
