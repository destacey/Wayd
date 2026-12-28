'use client'

import PageTitle from '@/src/components/common/page-title'
import { Skeleton } from 'antd'

export default function AdminAccessLoading() {
  return (
    <div className="page-gutters">
      <PageTitle title="Admin Access" />
      <Skeleton active />
    </div>
  )
}
