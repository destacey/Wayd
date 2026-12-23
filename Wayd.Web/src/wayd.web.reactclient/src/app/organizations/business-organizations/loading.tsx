'use client'

import PageTitle from '@/src/components/common/page-title'
import { Skeleton } from 'antd'

export default function BusinessOrganizationsLoading() {
  return (
    <div className="page-gutters">
      <PageTitle title="Business Organizations" />
      <Skeleton active />
    </div>
  )
}
