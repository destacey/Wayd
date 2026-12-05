'use client'

import { Modal } from 'antd'
import { useEffect } from 'react'
import WorkItemsCumulativeFlowChart from './work-items-cumulative-flow-chart'
import { useGetObjectiveWorkItemMetricsQuery } from '@/src/store/features/planning/planning-interval-api'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage } from '@/src/utils'

export interface WorkItemsDashboardModalProps {
  showDashboard: boolean
  planningIntervalKey: number
  objectiveKey: number
  onModalClose: () => void
}

const WorkItemsDashboardModal = (props: WorkItemsDashboardModalProps) => {
  const {
    data: workItemsData,
    isLoading,
    error,
  } = useGetObjectiveWorkItemMetricsQuery({
    planningIntervalKey: props.planningIntervalKey.toString(),
    objectiveKey: props.objectiveKey.toString(),
  })
  const messageApi = useMessage()

  useEffect(() => {
    if (error) {
      messageApi.error(
        apiErrorMessage(
          error,
          'An error occurred while loading the work item metrics.',
        ),
      )
    }
  }, [error, messageApi])

  return (
    <>
      <Modal
        title="Work Items Dashboard"
        width={'80vw'}
        open={props.showDashboard}
        onCancel={props.onModalClose}
        footer={null}
        okText="Close"
        confirmLoading={isLoading}
        destroyOnHidden={true}
      >
        {/* Embedded: the modal's own title already names the chart, so a
            bordered card with a second heading beneath it reads as doubled
            chrome. */}
        <WorkItemsCumulativeFlowChart
          workItems={workItemsData ?? []}
          isLoading={isLoading}
          embedded
        />
      </Modal>
    </>
  )
}

export default WorkItemsDashboardModal
