'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { useReleaseEmployeeMutation } from '@/src/store/features/organizations/employee-api'
import { toCalendarDate } from '@/src/utils'
import { DatePicker, Flex, Form, Modal, Typography } from 'antd'
import type { Dayjs } from 'dayjs'

const { Text } = Typography

export interface ReleaseEmployeeFormProps {
  employeeId: string
  employeeName: string
  onFormSave: () => void
  onFormCancel: () => void
}

interface ReleaseEmployeeFormValues {
  accessEndDate: Dayjs
}

/** Releases a synced employee to Wayd's admins, with the last day the employee keeps access. */
const ReleaseEmployeeForm = ({
  employeeId,
  employeeName,
  onFormSave,
  onFormCancel,
}: ReleaseEmployeeFormProps) => {
  const messageApi = useMessage()
  const [releaseEmployee] = useReleaseEmployeeMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<ReleaseEmployeeFormValues>({
      onSubmit: async (values) => {
        const response = await releaseEmployee({
          id: employeeId,
          accessEndDate: toCalendarDate(values.accessEndDate),
        })
        if (response.error) throw response.error
        messageApi.success(`Released ${employeeName} to Wayd.`)
        return true
      },
      onComplete: onFormSave,
      onCancel: onFormCancel,
      errorMessage: `An unexpected error occurred while releasing ${employeeName}.`,
      permission: 'Permissions.Employees.Update',
    })

  return (
    <Modal
      title={`Release ${employeeName}?`}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Release"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text>
          The people sync stops writing this employee, and Wayd&apos;s admins
          manage it from now on. Whether the employee is active does not change.
        </Text>
        <Text type="secondary">
          If the people system still sends this person, its next sync takes the
          employee back.
        </Text>
        <Form
          form={form}
          size="small"
          layout="vertical"
          name="release-employee-form"
        >
          <Form.Item
            name="accessEndDate"
            label="Access End Date"
            help="The last day the employee keeps access, today or later in the system's time zone. Once it has passed, the employee is deactivated."
            rules={[{ required: true, message: 'Choose an access end date.' }]}
          >
            {/* No disabledDate: the server checks the day in the system's time
                zone, which the browser's may be ahead of or behind. */}
            <DatePicker />
          </Form.Item>
        </Form>
      </Flex>
    </Modal>
  )
}

export default ReleaseEmployeeForm
