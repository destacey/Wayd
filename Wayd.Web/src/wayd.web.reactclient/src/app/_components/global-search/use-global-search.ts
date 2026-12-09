'use client'

import { useCallback, useEffect, useRef, useState } from 'react'

export type SearchScope = 'app' | 'docs'

export function useGlobalSearch() {
  const [open, setOpen] = useState(false)
  const requestedScopeRef = useRef<SearchScope | null>(null)

  const openSearch = () => setOpen(true)
  const closeSearch = () => setOpen(false)

  // Ctrl+K opens the modal on the app scope. While it is open, the modal's own
  // keydown handler takes Ctrl+K to switch scope.
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key === 'k') {
        e.preventDefault()
        if (!open) {
          requestedScopeRef.current = 'app'
          setOpen(true)
        }
      }
    }

    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [open])

  /**
   * The scope the keyboard shortcut requested, if any; cleared on read so it
   * applies to one opening only.
   */
  const consumeRequestedScope = useCallback((): SearchScope | null => {
    const scope = requestedScopeRef.current
    requestedScopeRef.current = null
    return scope
  }, [])

  return { open, openSearch, closeSearch, consumeRequestedScope }
}
