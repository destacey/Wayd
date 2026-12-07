'use client'

import { TenantMigrationCandidateDto } from '@/src/services/api/wayd.schemas'
import {
  useGetTenantMigrationCandidatesQuery,
  useStageBulkTenantMigrationMutation,
} from '@/src/store/features/user-management/oidc-providers-api'
import { useMessage } from '@/src/components/contexts/messaging'
import { WaydEmpty } from '@/src/components/common'
import { useConfirmModal } from '@/src/hooks'
import {
  errorsByField,
  toApiResponseError,
  VALIDATION_FAILED_MESSAGE,
} from '@/src/utils'
import {
  Alert,
  Button,
  Flex,
  Modal,
  Select,
  Space,
  Spin,
  Table,
  Tag,
  Typography,
} from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { useMemo, useState } from 'react'

const { Text } = Typography

/** The request properties a 422 can name, each shown under its own control. */
type StageField = 'sourceTenantId' | 'targetTenantId' | 'userIds'
const STAGE_FIELDS: readonly string[] = [
  'sourceTenantId',
  'targetTenantId',
  'userIds',
] satisfies StageField[]

// Matches StageBulkTenantMigrationCommandValidator.MaxUserIds on the backend.
const MAX_SELECTION = 500

export interface StageTenantMigrationFormProps {
  providerId: string
  allowedTenantIds: string[]
  onFormComplete: () => void
  onFormCancel: () => void
}

const columns: ColumnsType<TenantMigrationCandidateDto> = [
  {
    title: 'User',
    dataIndex: 'userName',
    key: 'userName',
    render: (_, record) => (
      <Space orientation="vertical" size={0}>
        <Text>
          {[record.firstName, record.lastName].filter(Boolean).join(' ') ||
            record.userName}
        </Text>
        <Text type="secondary">{record.email ?? record.userName}</Text>
      </Space>
    ),
  },
  {
    title: 'Status',
    dataIndex: 'isActive',
    key: 'isActive',
    width: 110,
    render: (isActive: boolean) =>
      isActive ? <Tag color="success">Active</Tag> : <Tag>Inactive</Tag>,
  },
]

const StageTenantMigrationForm = ({
  providerId,
  allowedTenantIds,
  onFormComplete,
  onFormCancel,
}: StageTenantMigrationFormProps) => {
  const messageApi = useMessage()

  const [sourceTenantId, setSourceTenantId] = useState<string>()
  const [targetTenantId, setTargetTenantId] = useState<string>()
  const [selectedUserIds, setSelectedUserIds] = useState<string[]>([])
  const [fieldErrors, setFieldErrors] = useState<
    Partial<Record<StageField, string>>
  >({})

  const [stageBulkMigration] = useStageBulkTenantMigrationMutation()

  const {
    data: candidates,
    isFetching: isLoadingCandidates,
    error: candidatesError,
    refetch: refetchCandidates,
  } = useGetTenantMigrationCandidatesQuery(
    { providerId, sourceTenantId: sourceTenantId! },
    { skip: !sourceTenantId },
  )

  const sourceOptions = useMemo(
    () => allowedTenantIds.map((t) => ({ label: t, value: t })),
    [allowedTenantIds],
  )

  // The target list excludes the chosen source — you can't migrate a tenant to itself.
  const targetOptions = useMemo(
    () =>
      allowedTenantIds
        .filter((t) => t !== sourceTenantId)
        .map((t) => ({ label: t, value: t })),
    [allowedTenantIds, sourceTenantId],
  )

  const overCap = selectedUserIds.length > MAX_SELECTION
  // The selection is made from the candidates as listed, so not while they
  // reload or after a reload failed.
  const canSubmit =
    !!sourceTenantId &&
    !!targetTenantId &&
    selectedUserIds.length > 0 &&
    !overCap &&
    !isLoadingCandidates &&
    !candidatesError

  const clearFieldError = (field: StageField) =>
    setFieldErrors(({ [field]: _, ...rest }) => rest)

  const handleSourceChange = (value: string) => {
    setSourceTenantId(value)
    setSelectedUserIds([])
    clearFieldError('sourceTenantId')
    clearFieldError('userIds')
    // Clear the target if it now collides with the new source.
    if (value === targetTenantId) {
      setTargetTenantId(undefined)
    }
  }

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      if (!canSubmit) return false
      let result
      try {
        result = await stageBulkMigration({
          providerId,
          request: {
            sourceTenantId: sourceTenantId!,
            targetTenantId: targetTenantId!,
            userIds: selectedUserIds,
          },
        }).unwrap()
      } catch (error) {
        // The tenants and selection live in state, not antd fields, so a
        // 422's messages are put under their controls here.
        const response = toApiResponseError(error)
        const errors =
          response?.status === 422 && response.errors
            ? errorsByField(response.errors, (key) => {
                const field = key.replace(/\[\d+\]$/, '')
                return STAGE_FIELDS.includes(field) ? field : undefined
              })
            : {}
        if (Object.keys(errors).length === 0) throw error
        setFieldErrors(
          Object.fromEntries(
            Object.entries(errors).map(([field, e]) => [field, e.join(' ')]),
          ),
        )
        messageApi.error(VALIDATION_FAILED_MESSAGE)
        return false
      }

      const skippedCount = result.skipped?.length ?? 0
      if (skippedCount > 0) {
        messageApi.warning(
          `${result.stagedCount} user(s) staged. ${skippedCount} skipped (no longer eligible).`,
        )
      } else {
        messageApi.success(
          `${result.stagedCount} user(s) staged. Each rebind completes on the user’s next sign-in from the target tenant.`,
        )
      }
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage: 'An unexpected error occurred while staging the migration.',
    permission: 'Permissions.Users.Update',
  })

  return (
    <Modal
      title="Stage Tenant Migration"
      open={isOpen}
      width={720}
      onOk={handleOk}
      okText={`Stage migration for ${selectedUserIds.length} user(s)`}
      okButtonProps={{ disabled: !canSubmit }}
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="middle">
        <Alert
          type="info"
          showIcon
          description="Select a source and target tenant, choose the users to move, then stage the migration. Each user’s rebind completes automatically on their next sign-in from the target tenant; their identity and links are preserved."
        />

        <Space wrap size="large">
          <Space orientation="vertical" size={4}>
            <Text strong>Source tenant</Text>
            <Select
              style={{ minWidth: 320 }}
              placeholder="Select the tenant to migrate from"
              options={sourceOptions}
              value={sourceTenantId}
              onChange={handleSourceChange}
              status={fieldErrors.sourceTenantId ? 'error' : undefined}
            />
            {fieldErrors.sourceTenantId && (
              <Text type="danger">{fieldErrors.sourceTenantId}</Text>
            )}
          </Space>
          <Space orientation="vertical" size={4}>
            <Text strong>Target tenant</Text>
            <Select
              style={{ minWidth: 320 }}
              placeholder="Select the tenant to migrate to"
              options={targetOptions}
              value={targetTenantId}
              onChange={(value: string) => {
                setTargetTenantId(value)
                clearFieldError('targetTenantId')
              }}
              disabled={!sourceTenantId}
              status={fieldErrors.targetTenantId ? 'error' : undefined}
            />
            {fieldErrors.targetTenantId && (
              <Text type="danger">{fieldErrors.targetTenantId}</Text>
            )}
          </Space>
        </Space>

        {overCap && (
          <Alert
            type="warning"
            showIcon
            description={`Select at most ${MAX_SELECTION} users per migration.`}
          />
        )}

        {!sourceTenantId ? (
          <WaydEmpty message="Select a source tenant to list its users." />
        ) : candidatesError ? (
          // An empty table would read as no one left to migrate. Ahead of the
          // spinner, so a Retry keeps it up while it runs.
          <Alert
            type="error"
            showIcon
            title="Failed to load the users on this tenant."
            action={
              <Button
                size="small"
                loading={isLoadingCandidates}
                onClick={() => refetchCandidates()}
              >
                Retry
              </Button>
            }
          />
        ) : isLoadingCandidates ? (
          <Spin />
        ) : (
          <>
            {fieldErrors.userIds && (
              <Text type="danger">{fieldErrors.userIds}</Text>
            )}
            <Table<TenantMigrationCandidateDto>
              rowKey="userId"
              size="small"
              columns={columns}
              dataSource={candidates ?? []}
              pagination={{ pageSize: 10, hideOnSinglePage: true }}
              scroll={{ y: 320 }}
              locale={{
                emptyText: (
                  <WaydEmpty message="No users on the selected source tenant without a pending migration." />
                ),
              }}
              rowSelection={{
                selectedRowKeys: selectedUserIds,
                onChange: (keys) => {
                  setSelectedUserIds(keys as string[])
                  clearFieldError('userIds')
                },
              }}
            />
          </>
        )}
      </Flex>
    </Modal>
  )
}

export default StageTenantMigrationForm
