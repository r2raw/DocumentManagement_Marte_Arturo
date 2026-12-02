import { useState } from 'react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { Archive, ChevronRight, Files, Moon, PanelLeft, Sun, Upload } from 'lucide-react'
import UploadWorkspace from './features/documents/UploadWorkspace'
import DocumentsTable from './features/documents/DocumentsTable'

const queryClient = new QueryClient()

function getTheme(): 'light' | 'dark' {
  const saved = localStorage.getItem('document-management-theme')
  if (saved === 'light' || saved === 'dark') return saved
  return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'
}

export default function App() {
  const [theme, setTheme] = useState(getTheme)
  const [collapsed, setCollapsed] = useState(() => window.matchMedia('(max-width: 700px)').matches)
  const dark = theme === 'dark'
  const archived = window.location.pathname.replace(/\/$/, '') === '/archive'

  return (
    <QueryClientProvider client={queryClient}>
      <div className="shell" data-theme={theme} data-collapsed={collapsed}>
        <a className="skip" href="#main">Skip to content</a>
        <header className="topbar">
          <button className="icon-button" aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'} aria-controls="sidebar"
            aria-expanded={!collapsed} onClick={() => setCollapsed(!collapsed)}><PanelLeft size={20} /></button>
          <span className="branding"><span><Files size={19} /></span> Document Management</span>
          <button className="icon-button theme-toggle" aria-label={dark ? 'Use light theme' : 'Use dark theme'} onClick={() => {
            const next = dark ? 'light' : 'dark'
            setTheme(next)
            localStorage.setItem('document-management-theme', next)
          }}>{dark ? <Sun size={19} /> : <Moon size={19} />}</button>
        </header>
        <aside id="sidebar" hidden={collapsed}>
          <nav aria-label="Workspace">
            <a href={archived ? '/#documents' : '#documents'}><Files size={18} /> Documents</a>
            <a href={archived ? '/#upload' : '#upload'}><Upload size={18} /> Upload</a>
            <a href="/archive" aria-current={archived ? 'page' : undefined}><Archive size={18} /> Archive</a>
          </nav>
        </aside>
        <main id="main" tabIndex={-1}>
          <div className="workspace">
            <div className="breadcrumb"><span>Workspace</span><ChevronRight size={14} /><span>{archived ? 'Archive' : 'Documents'}</span></div>
            <h1>{archived ? 'Archive' : 'Document management'}</h1>
            <DocumentsTable archived={archived} />
            {!archived && <UploadWorkspace />}
          </div>
        </main>
      </div>
    </QueryClientProvider>
  )
}
