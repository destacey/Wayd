'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import { useActivateEmployeeMutation } from '@/src/store/features/organizations/employee-api'
import {
  type CalendarDate,
  compareCalendarDates,
  parseCalendarDate,
  toCalendarDate,
  todayCalendarDate,
} from '@/src/utils'
import { DatePicker, Flex, Form, Modal, Typography } from 'antd'
import type { Dayjs } from 'dayjs'

const { Text } = Typography

export interface ActivateEmployeeFormProps {
  employeeId: string
  employeeName: string
  /** The employee's current last day of access, offered while it is still ahead. */
  accessEndDate?: CalendarDate | null
  onFormSave: () => void
  onFormCancel: () => void
}

interface ActivateEmployeeFormValues {
  accessEndDate: Dayjs
}

/**
 * Gives an inactive employee Wayd owns its access back, with the last day it
 * keeps it. Most are inactive because that day passed, so a later one is
 * usually needed.
 */
const ActivateEmployeeForm = ({
  employeeId,
  employeeName,
  accessEndDate,
  onFormSave,
  onFormCancel,
}: ActivateEmployeeFormProps) => {
  const messageApi = useMessage()
  // A day that has passed would only be refused, so the user starts from an
  // empty picker instead. The browser's today stands in for the system's here;
  // the server decides.
  const startingAccessEndDate =
    accessEndDate &&
    compareCalendarDates(accessEndDate, todayCalendarDate()) >= 0
      ? parseCalendarDate(accessEndDate)
      : undefined
  const [activateEmployee] = useActivateEmployeeMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<ActivateEmployeeFormValues>({
      onSubmit: async (values) => {
        const response = await activateEmployee({
          id: employeeId,
          accessEndDate: toCalendarDate(values.accessEndDate),
        })
        if (response.error) throw response.error
        messageApi.success(`Activated ${employeeName}.`)
        return true
      },
      onComplete: onFormSave,
      onCancel: onFormCancel,
      errorMessage: `An unexpected error occurred while activating ${employeeName}.`,
      permission: 'Permissions.Employees.Update',
    })

  return (
    <Modal
      title={`Activate ${employeeName}?`}
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Activate"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex vertical gap="small">
        <Text>
          The employee is active again until its access end date has passed.
        </Text>
        <Form
          form={form}
          size="small"
          layout="vertical"
          name="activate-employee-form"
          initialValues={{ accessEndDate: startingAccessEndDate }}
        >
          <Form.Item
            name="accessEndDate"
            label="Access End Date"
            help="The last day the employee keeps access, today or later in the system's time zone."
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

export default ActivateEmployeeForm
