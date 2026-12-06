'use client'

import PageTitle from '@/src/components/common/page-title'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import { useGetWorkspacesQuery } from '@/src/store/features/work-management/workspace-api'
import { useEffect, useState } from 'react'
import { Segmented } from 'antd'
import type { SegmentedLabeledOption } from 'antd/es/segmented'
import { AppstoreOutlined, MenuOutlined } from '@ant-design/icons'
import { WorkspacesCardGrid, WorkspacesGrid } from './_components'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage } from '@/src/utils'

enum Views {
  Cards,
  List,
}

const viewSelectorOptions: SegmentedLabeledOption[] = [
  {
    value: Views.Cards,
    icon: <AppstoreOutlined alt="Cards" title="Cards" />,
  },
  {
    value: Views.List,
    icon: <MenuOutlined alt="List" title="List" />,
  },
]

const WorkspacesPage: React.FC = () => {
  useDocumentTitle('Workspaces')
  const [currentView, setCurrentView] = useState<string | number>(Views.Cards)

  // TODO: add the ability to filter by active/inactive workspaces on both views

  const {
    data: workspaceData,
    isLoading,
    error,
    refetch,
  } = useGetWorkspacesQuery(true)

  const messageApi = useMessage()

  useEffect(() => {
    if (error) {
      messageApi.error(apiErrorMessage(error, 'Failed to load the workspaces.'))
    }
  }, [error, messageApi])

  const viewSelector = (
    <Segmented
      options={viewSelectorOptions}
      value={currentView}
      onChange={setCurrentView}
    />
  )

  return (
    <div className="page-gutters">
      <PageTitle title="Workspaces" />
      {currentView === Views.Cards ? (
        <WorkspacesCardGrid
          workspaces={workspaceData ?? []}
          viewSelector={viewSelector}
          isLoading={isLoading}
        />
      ) : (
        <WorkspacesGrid
          workspaces={workspaceData ?? []}
          viewSelector={viewSelector}
          isLoading={isLoading}
          refetch={refetch}
        />
      )}
    </div>
  )
}

const WorkspacesPageWithAuthorization = authorizePage(
  WorkspacesPage,
  'Permission',
  'Permissions.Workspaces.View',
)

export default WorkspacesPageWithAuthorization
