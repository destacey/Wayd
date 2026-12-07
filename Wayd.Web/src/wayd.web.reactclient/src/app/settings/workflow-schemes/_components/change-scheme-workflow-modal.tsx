'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import {
  StatusWorkflowState,
  WorkflowSchemeDetailsDto,
} from '@/src/services/api/wayd.schemas'
import {
  useGetStatusWorkflowQuery,
  useGetStatusWorkflowsQuery,
} from '@/src/store/features/common/status-workflows-api'
import {
  useChangeWorkflowSchemeDefaultMutation,
  useGetRecordTypesQuery,
  usePreviewWorkflowSchemeDefaultQuery,
  usePreviewWorkflowSchemeEntryQuery,
  useSetWorkflowSchemeEntryMutation,
} from '@/src/store/features/common/workflow-schemes-api'
import { apiErrorMessage, formErrorFeedback } from '@/src/utils'
import {
  Alert,
  Button,
  Flex,
  Modal,
  Select,
  Skeleton,
  Steps,
  Typography,
} from 'antd'
import { useState } from 'react'
import StatusRemapTable from '../../status-workflows/_components/status-remap-table'

const { Text } = Typography

/**
 * What is being changed: one record type's entry (an existing one, or a type
 * picked here), removing an entry so the type follows the default, or the
 * scheme's default.
 */
export type SchemeWorkflowChange =
  | { kind: 'entry'; recordTypeId?: string }
  | { kind: 'remove-entry'; recordTypeId: string }
  | { kind: 'default' }

export interface ChangeSchemeWorkflowModalProps {
  scheme: WorkflowSchemeDetailsDto
  change: SchemeWorkflowChange
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * Stepped like a workflow reassignment: the change can move records in every
 * scope on the scheme, so the mapping is reviewed before it runs.
 */
const ChangeSchemeWorkflowModal = ({
  scheme,
  change,
  onFormComplete,
  onFormCancel,
}: ChangeSchemeWorkflowModalProps) => {
  const messageApi = useMessage()

  const isRemoval = change.kind === 'remove-entry'

  // Removing an entry has nothing to choose — the type goes back to the
  // default — so the modal opens on the review.
  const [step, setStep] = useState<number>(isRemoval ? 1 : 0)
  const [recordTypeId, setRecordTypeId] = useState<string | undefined>(
    change.kind === 'default' ? undefined : change.recordTypeId,
  )
  const [chosenWorkflowId, setWorkflowId] = useState<string | undefined>()
  const [decisions, setDecisions] = useState<Record<string, string>>({})

  const [setEntry, { isLoading: isSettingEntry }] =
    useSetWorkflowSchemeEntryMutation()
  const [changeDefault, { isLoading: isChangingDefault }] =
    useChangeWorkflowSchemeDefaultMutation()

  const workflows = useGetStatusWorkflowsQuery({
    ownerType: scheme.owner.key,
    state: StatusWorkflowState.Published,
  })

  // Only adding an entry picks a record type.
  const picksRecordType = change.kind === 'entry' && !change.recordTypeId
  const recordTypes = useGetRecordTypesQuery(scheme.owner.key, {
    skip: !picksRecordType,
  })

  // What step 0 offers to choose from; a failed load offers Retry instead.
  const choicesFailed =
    (workflows.error !== undefined && !workflows.isFetching) ||
    (picksRecordType &&
      recordTypes.error !== undefined &&
      !recordTypes.isFetching)
  const retryChoices = () => {
    if (workflows.error !== undefined) workflows.refetch()
    if (recordTypes.error !== undefined) recordTypes.refetch()
  }

  const entry = scheme.entries.find((e) => e.recordType.id === recordTypeId)
  const currentWorkflowId =
    change.kind === 'default'
      ? scheme.defaultWorkflow.id
      : (entry?.workflow.id ?? scheme.defaultWorkflow.id)

  const isEntry = change.kind !== 'default'
  // Where the change sends records: the default when an entry is removed.
  const workflowId = isRemoval ? scheme.defaultWorkflow.id : chosenWorkflowId
  const ready = !!workflowId && (!isEntry || !!recordTypeId)

  const entryPreview = usePreviewWorkflowSchemeEntryQuery(
    {
      schemeId: scheme.id,
      recordTypeId: recordTypeId!,
      workflowId: isRemoval ? undefined : workflowId,
    },
    { skip: !isEntry || !ready || step === 0 },
  )
  const defaultPreview = usePreviewWorkflowSchemeDefaultQuery(
    { schemeId: scheme.id, workflowId: workflowId! },
    { skip: isEntry || !ready || step === 0 },
  )
  const {
    data: preview,
    isFetching: isPreviewLoading,
    error: previewError,
    refetch: refetchPreview,
  } = isEntry ? entryPreview : defaultPreview

  const {
    data: target,
    isFetching: isTargetLoading,
    error: targetError,
    refetch: refetchTarget,
  } = useGetStatusWorkflowQuery(workflowId!, {
    skip: !workflowId,
  })

  const previewFailed = previewError !== undefined && !isPreviewLoading
  // The remap table offers the target's statuses, so it waits for them.
  const targetFailed = targetError !== undefined && !isTargetLoading
  const reviewReady =
    !!preview &&
    !!target &&
    !isPreviewLoading &&
    !previewFailed &&
    !targetFailed

  // Re-seeded per preview, so switching workflows cannot carry stale choices
  // into a different target.
  const [seededPreview, setSeededPreview] = useState<typeof preview>()
  if (preview !== seededPreview) {
    setSeededPreview(preview)
    setDecisions(
      Object.fromEntries(
        (preview?.moves ?? []).flatMap((move) =>
          move.remap.entries
            .filter((e) => e.to)
            .map((e) => [e.from.id, e.to!.id]),
        ),
      ),
    )
  }

  const recordsMove =
    !!preview && preview.assignedScopeCount > 0 && preview.moves.length > 0
  const isComplete =
    !!preview &&
    (!recordsMove ||
      preview.moves.every((move) =>
        move.remap.entries.every((e) => decisions[e.from.id]),
      ))

  const onSubmit = async () => {
    const request = {
      decisions: Object.entries(decisions).map(
        ([fromStatusId, toStatusId]) => ({
          fromStatusId,
          toStatusId,
        }),
      ),
    }

    try {
      const moved = isEntry
        ? await setEntry({
            schemeId: scheme.id,
            recordTypeId: recordTypeId!,
            request: {
              ...request,
              workflowId: isRemoval ? undefined : workflowId,
            },
          }).unwrap()
        : await changeDefault({
            schemeId: scheme.id,
            request: { ...request, workflowId: workflowId! },
          }).unwrap()

      messageApi.success(
        `Scheme updated. ${moved?.toLocaleString() ?? 0} record(s) moved.`,
      )
      onFormComplete()
    } catch (error) {
      // The review has no form fields, so a 422 shows its messages.
      messageApi.error(
        formErrorFeedback(
          error,
          'An error occurred while changing the scheme. Please try again.',
          { fieldNames: [] },
        ).message,
      )
    }
  }

  // Adding offers only active types without an entry; an existing entry is
  // changed from its own row.
  const withEntries = new Set(scheme.entries.map((e) => e.recordType.id))
  const recordTypeOptions = (recordTypes.data ?? [])
    .filter((r) => r.isActive && !withEntries.has(r.id))
    .map((r) => ({ value: r.id, label: r.name }))

  const workflowOptions = (workflows.data ?? [])
    .filter((w) => w.id !== currentWorkflowId)
    .map((w) => ({ value: w.id, label: w.name }))

  const title =
    change.kind === 'default'
      ? 'Change Default Workflow'
      : isRemoval
        ? `Remove ${entry?.recordType.name ?? 'Record Type'} Entry`
        : entry
          ? `Change ${entry.recordType.name} Workflow`
          : 'Add Record Type Entry'

  const okDisabled =
    (step === 0 && (!ready || choicesFailed)) ||
    (step === 1 && (!reviewReady || !preview?.canMoveRecords || !isComplete))

  return (
    <Modal
      title={title}
      open
      width={step === 0 ? 520 : 760}
      okText={step === 1 ? 'Apply' : 'Next'}
      okButtonProps={{
        disabled: okDisabled,
        danger: step === 1 && recordsMove,
      }}
      confirmLoading={isSettingEntry || isChangingDefault}
      onOk={() => (step === 1 ? onSubmit() : setStep(1))}
      onCancel={() => (step === 0 || isRemoval ? onFormCancel() : setStep(0))}
      cancelText={step === 0 || isRemoval ? 'Cancel' : 'Back'}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap={16}>
        <Steps
          size="small"
          current={step}
          items={[{ title: 'Workflow' }, { title: 'Review' }]}
        />

        {step === 0 && choicesFailed && (
          <Alert
            type="error"
            showIcon
            title={
              workflows.error !== undefined
                ? 'Failed to load the workflows to choose from.'
                : 'Failed to load the record types to choose from.'
            }
            action={
              <Button size="small" onClick={retryChoices}>
                Retry
              </Button>
            }
          />
        )}

        {step === 0 && !choicesFailed && (
          <Flex vertical gap={12}>
            {picksRecordType && (
              <Select
                aria-label="Record type"
                placeholder="Select a record type"
                value={recordTypeId}
                onChange={setRecordTypeId}
                loading={recordTypes.isFetching}
                options={recordTypeOptions}
              />
            )}
            <Text type="secondary">
              {isEntry && !entry
                ? `Follows the default now: ${scheme.defaultWorkflow.name}.`
                : `Follows now: ${entry?.workflow.name ?? scheme.defaultWorkflow.name}.`}
            </Text>
            <Select
              aria-label="Workflow"
              placeholder="Select a published workflow"
              value={workflowId}
              onChange={setWorkflowId}
              loading={workflows.isFetching}
              options={workflowOptions}
            />
          </Flex>
        )}

        {step === 1 && (previewFailed || targetFailed) && (
          <Alert
            type="error"
            showIcon
            title={
              previewFailed
                ? apiErrorMessage(
                    previewError,
                    'The change could not be previewed.',
                  )
                : 'Failed to load the workflow to move to.'
            }
            action={
              <Button
                size="small"
                onClick={() =>
                  previewFailed ? refetchPreview() : refetchTarget()
                }
              >
                Retry
              </Button>
            }
          />
        )}

        {step === 1 && !previewFailed && !targetFailed && !reviewReady && (
          <Skeleton active />
        )}

        {step === 1 && reviewReady && preview && (
          <Flex vertical gap={12}>
            {!recordsMove && (
              <Alert
                type="info"
                showIcon
                title={
                  preview.assignedScopeCount === 0
                    ? 'No scope follows this scheme yet, so no records move.'
                    : 'No records change workflow.'
                }
              />
            )}
            {recordsMove && !preview.canMoveRecords && (
              <Alert
                type="error"
                showIcon
                title={`${scheme.owner.name} records cannot be moved between workflows by record type yet, so this scheme cannot change while ${preview.assignedScopeCount} scope(s) follow it.`}
              />
            )}
            {recordsMove && preview.canMoveRecords && (
              <>
                <Text>
                  {`Moves ${preview.affectedRecordCount.toLocaleString()} record(s) in ${preview.assignedScopeCount} scope(s).`}
                </Text>
                {preview.moves.map((move) => (
                  <StatusRemapTable
                    key={`${move.recordType?.id ?? 'default'}-${move.remap.from.id}`}
                    entries={move.remap.entries}
                    targetStatuses={target!.statuses}
                    decisions={decisions}
                    onChange={(fromStatusId, toStatusId) =>
                      setDecisions((d) => ({
                        ...d,
                        [fromStatusId]: toStatusId,
                      }))
                    }
                  />
                ))}
              </>
            )}
          </Flex>
        )}
      </Flex>
    </Modal>
  )
}

export default ChangeSchemeWorkflowModal
