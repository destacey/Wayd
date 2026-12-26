'use client'

import { Form, Input, Modal, DatePicker, Alert, Radio } from 'antd'
import { useMessage } from '@/src/components/contexts/messaging'
import dayjs, { Dayjs } from 'dayjs'
import { ExclamationCircleOutlined } from '@ant-design/icons'
import { useCreatePersonalAccessTokenMutation } from '@/src/store/features/user-management/personal-access-tokens-api'
import { useModalForm } from '@/src/hooks'
import { TokenScope } from '@/src/services/api/wayd.schemas'
import { toInstant } from '@/src/utils/instant'

const { Item } = Form

export interface CreatePersonalAccessTokenFormProps {
  onFormCreate: (token: string) => void
  onFormCancel: () => void
}

interface CreateTokenFormValues {
  name: string
  expiresAt: Dayjs
  scope: TokenScope
}

const CreatePersonalAccessTokenForm = ({
  onFormCreate,
  onFormCancel,
}: CreatePersonalAccessTokenFormProps) => {
  const messageApi = useMessage()

  const [createToken] = useCreatePersonalAccessTokenMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<CreateTokenFormValues>({
      onSubmit: async (values: CreateTokenFormValues) => {
        // A failure throws before the secret is handed on, so it is never shown
        // for a token that was not created.
        const created = await createToken({
          name: values.name,
          expiresAt: toInstant(values.expiresAt),
          scope: values.scope,
        }).unwrap()

        messageApi.success('Personal access token created successfully')
        onFormCreate(created.token)
        // Stays open beneath the one-time display of the secret, which closes both.
        return false
      },
      onComplete: () => {},
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while creating the PAT. Please try again.',
    })

  return (
    <Modal
      title="Create Personal Access Token"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Create"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
      width={600}
    >
      <Alert
        title="Important"
        description="After creation, the token will only be shown once. Make sure to copy it to a secure location."
        type="warning"
        showIcon
        icon={<ExclamationCircleOutlined />}
        style={{ marginBottom: 16 }}
      />
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="create-personal-access-token-form"
        initialValues={{
          expiresAt: dayjs().add(1, 'year'),
          scope: TokenScope.Write,
        }}
      >
        <Item
          label="Token Name"
          name="name"
          rules={[
            { required: true, message: 'Please enter a name for this token' },
            { max: 100, message: 'Name must be 100 characters or less' },
          ]}
        >
          <Input placeholder="e.g., CI/CD Pipeline, Personal Script" />
        </Item>

        <Item
          name="scope"
          label="Access"
          help="A token never has a permission your account lacks."
          rules={[{ required: true, message: 'Choose what the token can do' }]}
        >
          <Radio.Group
            vertical
            options={[
              {
                value: TokenScope.Write,
                label:
                  'Full access: anything your account can do, except what needs admin access turned on',
              },
              {
                value: TokenScope.Read,
                label:
                  'Read-only access: view, search and export, but not change anything',
              },
            ]}
          />
        </Item>

        <Item
          name="expiresAt"
          label="Expiration Date"
          help="Maximum: 2 years from now."
          rules={[
            {
              required: true,
              message: 'Please enter an expiration date for this token',
            },
          ]}
        >
          <DatePicker
            showTime
            disabledDate={(current) => {
              const minDate = dayjs()
              const maxDate = dayjs().add(2, 'year')
              return current && (current < minDate || current > maxDate)
            }}
          />
        </Item>
      </Form>
    </Modal>
  )
}

export default CreatePersonalAccessTokenForm
