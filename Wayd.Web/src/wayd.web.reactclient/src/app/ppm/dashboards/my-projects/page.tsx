'use client'

import { useRouter } from 'next/navigation'
import { useEffect } from 'react'

/**
 * Forwards to the Projects Dashboard, whose Me scope replaces this page. Keep
 * the route: old links and installed PWAs still land here.
 */
const MyProjectsRedirectPage = () => {
  const router = useRouter()

  useEffect(() => {
    router.replace('/ppm/dashboards/projects')
  }, [router])

  return null
}

export default MyProjectsRedirectPage
