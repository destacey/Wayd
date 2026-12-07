'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import {
  StatusWorkflowState,
  WorkflowAssignmentDto,
} from '@/src/services/api/wayd.schemas'
import {
  useGetStatusWorkflowQuery,
  useGetStatusWorkflowsQuery,
  usePreviewStatusRemapQuery,
  useReassignWorkflowMutation,
} from '@/src/store/features/common/status-workflows-api'
import { formErrorFeedback } from '@/src/utils'
import {
  Alert,
  Button,
  Descriptions,
  Flex,
  Modal,
  Select,
  Skeleton,
  Steps,
  Typography,
} from 'antd'
import { useState } from 'react'
import StatusRemapTable from './status-remap-table'

const { Text } = Typography

export interface ReassignWorkflowModalProps {
  assignment: WorkflowAssignmentDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * Stepped rather than a single dialog: this rewrites every record of an owner
 * type, so the mapping is meant to be reviewed before it runs.
 */
const ReassignWorkflowModal = ({
  assignment,
  onFormComplete,
  onFormCancel,
}: ReassignWorkflowModalProps) => {
  const messageApi = useMessage()

  const [step, setStep] = useState<number>(0)
  const [targetId, setTargetId] = useState<string | undefined>()
  const [decisions, setDecisions] = useState<Record<string, string>>({})

  const [reassign, { isLoading: isSaving }] = useReassignWorkflowMutation()

  // The domain refuses a draft, a different owner type, and the current
  // workflow, so none are worth offering.
  const {
    data: workflows,
    error: workflowsError,
    isFetching: workflowsFetching,
    refetch: refetchWorkflows,
  } = useGetStatusWorkflowsQuery({
    ownerType: assignment.owner.key,
    state: StatusWorkflowState.Published,
  })

  const candidates = (workflows ?? []).filter(
    (w) => w.id !== assignment.workflow.id,
  )

  const {
    data: preview,
    isFetching: isPreviewLoading,
    error: previewError,
    refetch: refetchPreview,
  } = usePreviewStatusRemapQuery(
      { assignmentId: assignment.id, targetWorkflowId: targetId! },
      { skip: !targetId },
    )

  const {
    data: target,
    isFetching: isTargetLoading,
    error: targetError,
    refetch: refetchTarget,
  } = useGetStatusWorkflowQuery(targetId!, {
    skip: !targetId,
  })

  // A preview or target that failed is not shown even if an older copy is
  // cached: the mapping must be reviewed against what reassigning will use.
  const mappingFailed =
    (previewError !== undefined && !isPreviewLoading) ||
    (targetError !== undefined && !isTargetLoading)
  const retryMapping = () => {
    if (previewError !== undefined) refetchPreview()
    if (targetError !== undefined) refetchTarget()
  }

  // Re-seeded per preview, so switching targets cannot carry stale choices into
  // a different workflow.
  const [seededPreview, setSeededPreview] = useState<typeof preview>()
  if (preview !== seededPreview) {
    setSeededPreview(preview)
    if (preview) {
      setDecisions(
        Object.fromEntries(
          preview.entries
            .filter((entry) => entry.to)
            .map((entry) => [entry.from.id, entry.to!.id]),
        ),
      )
    }
  }

  const isComplete =
    preview !== undefined &&
    preview.entries.every((entry) => decisions[entry.from.id])

  const onSubmit = async () => {
    try {
      const moved = await reassign({
        assignmentId: assignment.id,
        request: {
          targetWorkflowId: targetId!,
          decisions: Object.entries(decisions).map(([fromStatusId, toStatusId]) => ({
            fromStatusId,
            toStatusId,
          })),
        },
      }).unwrap()

      messageApi.success(
        `${moved?.toLocaleString() ?? 0} record(s) moved to ${preview?.to.name}.`,
      )
      onFormComplete()
    } catch (error) {
      // Back to the mapping step with decisions intact: the likely failures are
      // fixable in place, and restarting would discard the whole review. The
      // mapping has no form fields, so a 422 shows its messages.
      messageApi.error(
        formErrorFeedback(
          error,
          'An error occurred while reassigning the workflow. Please try again.',
          { fieldNames: [] },
        ).message,
      )
      setStep(1)
    }
  }

  const steps = [
    { title: 'Target' },
    { title: 'Mapping' },
    { title: 'Confirm' },
  ]

  const okText = step === 2 ? 'Reassign' : 'Next'
  const okDisabled =
    (step === 0 && !targetId) ||
    (step === 1 && (!isComplete || isPreviewLoading || mappingFailed))

  return (
    <Modal
      title={`Change ${assignment.owner.name} Workflow`}
      open
      width={step === 0 ? 520 : 760}
      okText={okText}
      okButtonProps={{ disabled: okDisabled, danger: step === 2 }}
      confirmLoading={isSaving}
      onOk={() => (step === 2 ? onSubmit() : setStep(step + 1))}
      onCancel={() => (step === 0 ? onFormCancel() : setStep(step - 1))}
      cancelText={step === 0 ? 'Cancel' : 'Back'}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap={16}>
        <Steps size="small" current={step} items={steps} />

        {step === 0 && (
          <Flex vertical gap={12}>
            <Descriptions size="small" column={1}>
              <Descriptions.Item label="Currently using">
                {assignment.workflow.name}
              </Descriptions.Item>
            </Descriptions>
            {workflowsError !== undefined ? (
              <Alert
                type="error"
                showIcon
                title="Failed to load the workflows to move to."
                action={
                  <Button
                    size="small"
                    loading={workflowsFetching}
                    onClick={() => refetchWorkflows()}
                  >
                    Retry
                  </Button>
                }
              />
            ) : (
              <Select
                value={targetId}
                onChange={setTargetId}
                loading={workflowsFetching}
                placeholder="Choose a workflow to move to"
                options={candidates.map((w) => ({
                  value: w.id,
                  label: `${w.name} (${w.statusCount} statuses)`,
                }))}
                notFoundContent={
                  workflowsFetching
                    ? 'Loading…'
                    : 'No other published workflow for this type'
                }
              />
            )}
            <Alert
              type="info"
              showIcon
              title={`Every ${assignment.owner.name.toLowerCase()} will move to a status in the new workflow.`}
              description="Each move is recorded in the record's status history."
            />
          </Flex>
        )}

        {step === 1 && mappingFailed && (
          <Alert
            type="error"
            showIcon
            title="Failed to load the status mapping."
            action={
              <Button size="small" onClick={retryMapping}>
                Retry
              </Button>
            }
          />
        )}

        {step === 1 &&
          !mappingFailed &&
          (!preview || !target || isPreviewLoading) && <Skeleton active />}

        {step === 1 &&
          !mappingFailed &&
          preview &&
          target &&
          !isPreviewLoading && (
          <StatusRemapTable
            entries={preview.entries}
            targetStatuses={target.statuses}
            decisions={decisions}
            onChange={(fromStatusId, toStatusId) =>
              setDecisions((current) => ({
                ...current,
                [fromStatusId]: toStatusId,
              }))
            }
          />
        )}

        {step === 2 && preview && (
          <Flex vertical gap={12}>
            <Alert
              type="warning"
              showIcon
              title={`${preview.affectedRecordCount.toLocaleString()} record(s) will move.`}
              description={
                <Text>
                  From <Text strong>{preview.from.name}</Text> to{' '}
                  <Text strong>{preview.to.name}</Text>. This cannot be undone
                  automatically — moving back is another reassignment.
                </Text>
              }
            />
          </Flex>
        )}
      </Flex>
    </Modal>
  )
}

export default ReassignWorkflowModal
