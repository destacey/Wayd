'use client'

import { Result } from 'antd'
import { useReloadOnElevation } from '@/src/components/contexts/elevation'

// The global 404 page. Do not render it from a component; call `notFound()` from
// 'next/navigation', and Next.js shows it.
export default function NotFound() {
  // A private record reads as not found until its reader turns on admin access.
  useReloadOnElevation()

  return (
    <div className="page-gutters">
      <Result status="404" title="404" subTitle="Resource not found"></Result>
    </div>
  )
}
