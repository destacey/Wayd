'use client'

import { Button, Form, InputNumber, Skeleton } from 'antd'
import { useEffect, useState } from 'react'
import { useMessage } from '@/src/components/contexts/messaging'
import { toFormErrors } from '@/src/utils'
import { KpiMetricsSettingsDto } from '@/src/services/api/wayd.schemas'
import { useUpdateKpiMetricsSettingsMutation } from '@/src/store/features/admin/system-settings-api'

/** The settle period's bounds, as the API enforces them. */
export const MIN_SETTLE_DAYS = 2
export const MAX_SETTLE_DAYS = 90

interface KpiMetricsSettingsFormValues {
  settleDays: number
}

export interface KpiMetricsSettingsFormProps {
  settings: KpiMetricsSettingsDto | undefined
  isLoading: boolean
  canUpdate: boolean
}

const KpiMetricsSettingsForm = ({
  settings,
  isLoading,
  canUpdate,
}: KpiMetricsSettingsFormProps) => {
  const [form] = Form.useForm<KpiMetricsSettingsFormValues>()
  const [isDirty, setIsDirty] = useState(false)
  const messageApi = useMessage()
  const [updateKpiMetricsSettings, { isLoading: isSaving }] =
    useUpdateKpiMetricsSettingsMutation()

  // A fresh copy of the settings replaces the form's values, so nothing is
  // left unsaved.
  const [loadedSettings, setLoadedSettings] = useState(settings)
  if (settings !== loadedSettings) {
    setLoadedSettings(settings)
    if (settings) setIsDirty(false)
  }

  useEffect(() => {
    if (!settings) return
    form.setFieldsValue({ settleDays: settings.settleDays })
  }, [settings, form])

  const onFinish = async (values: KpiMetricsSettingsFormValues) => {
    try {
      const response = await updateKpiMetricsSettings({
        settleDays: values.settleDays,
      })
      if (response.error) {
        throw response.error
      }
      messageApi.success('KPI metrics settings saved.')
      setIsDirty(false)
    } catch (error: any) {
      if (error?.status === 422 && error.errors) {
        form.setFields(toFormErrors(error.errors))
        messageApi.error('Correct the validation error(s) to continue.')
      } else {
        messageApi.error(
          error?.detail ??
            'An error occurred while saving the KPI metrics settings.',
        )
      }
    }
  }

  if (isLoading) {
    return <Skeleton active paragraph={{ rows: 1 }} />
  }

  return (
    <Form
      form={form}
      layout="vertical"
      disabled={!canUpdate}
      onFinish={onFinish}
      onValuesChange={() => setIsDirty(true)}
      style={{ maxWidth: 480 }}
    >
      <Form.Item
        name="settleDays"
        label="Settle period (days)"
        extra="How many days after its snapshot day a value Wayd computed is recalculated once, to take in data synced late, and made final. A final value changes only when someone recalculates it. Applies to every metric-sourced KPI from the next snapshot run."
        rules={[{ required: true, message: 'Enter the settle period.' }]}
      >
        <InputNumber
          min={MIN_SETTLE_DAYS}
          max={MAX_SETTLE_DAYS}
          precision={0}
          aria-label="Settle period (days)"
        />
      </Form.Item>
      {canUpdate && (
        <Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            loading={isSaving}
            disabled={!isDirty}
          >
            Save
          </Button>
        </Form.Item>
      )}
    </Form>
  )
}

export default KpiMetricsSettingsForm
