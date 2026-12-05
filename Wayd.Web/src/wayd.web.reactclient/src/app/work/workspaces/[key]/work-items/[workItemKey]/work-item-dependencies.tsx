'use client'

import { WorkItemDependenciesGrid } from '@/src/components/common/work'
import { WorkItemDetailsDto } from '@/src/services/api/wayd.schemas'
import { useGetWorkItemDependenciesQuery } from '@/src/store/features/work-management/workspace-api'
import { useEffect } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage } from '@/src/utils'

export interface WorkItemDependenciesProps {
  workItem: WorkItemDetailsDto
}

const WorkItemDependencies: React.FC<WorkItemDependenciesProps> = ({
  workItem,
}) => {
  const {
    data: dependencyData,
    isLoading,
    error,
    refetch,
  } = useGetWorkItemDependenciesQuery(
    {
      workspaceIdOrKey: workItem.workspace.key,
      workItemKey: workItem.key,
    },
    { skip: !workItem },
  )

  const messageApi = useMessage()

  useEffect(() => {
    if (error) {
      messageApi.error(
        apiErrorMessage(error, 'Failed to load the dependencies.'),
      )
    }
  }, [error, messageApi])

  return (
    <WorkItemDependenciesGrid
      workItem={workItem}
      dependencies={dependencyData ?? []}
      isLoading={isLoading}
      refetch={refetch}
    />
  )
}

export default WorkItemDependencies
