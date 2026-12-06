'use client'

import { toInstant } from '@/src/utils/instant'
import { useMessage } from '@/src/components/contexts/messaging'
import { useModalForm } from '@/src/hooks'
import {
  MarkReleasePackageReleasedRequest,
  ReleasePackageDto,
} from '@/src/services/api/wayd.schemas'
import { useMarkReleasePackageReleasedMutation } from '@/src/store/features/product-management/release-packages-api'
import { DatePicker, Form, Modal } from 'antd'
import dayjs, { Dayjs } from 'dayjs'

const { Item } = Form

export interface MarkReleasePackageReleasedFormProps {
  releasePackage: ReleasePackageDto
  onFormComplete: () => void
  onFormCancel: () => void
}

interface MarkReleasePackageReleasedFormValues {
  releasedAt: Dayjs
}

/**
 * Records that a package shipped.
 *
 * The moment defaults to now but can be changed, because shipping is usually recorded after
 * the fact. Releasing closes the manifest — the domain refuses an amendment afterwards.
 */
const MarkReleasePackageReleasedForm = ({
  releasePackage,
  onFormComplete,
  onFormCancel,
}: MarkReleasePackageReleasedFormProps) => {
  const messageApi = useMessage()

  const [markReleased] = useMarkReleasePackageReleasedMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<MarkReleasePackageReleasedFormValues>({
      onSubmit: async (values: MarkReleasePackageReleasedFormValues) => {
        const request = {
          releasedAt: toInstant(values.releasedAt),
        } as MarkReleasePackageReleasedRequest

        await markReleased({
          id: releasePackage.id,
          cacheKey: releasePackage.key,
          request,
        }).unwrap()

        messageApi.success('Package marked as released.')
        return true
      },
      onComplete: onFormComplete,
      onCancel: onFormCancel,
      errorMessage:
        'An error occurred while releasing the package. Please try again.',
      permission: 'Permissions.Delivery.Update',
    })

  return (
    <Modal
      title="Mark Package Released"
      open={isOpen}
      onOk={handleOk}
      okButtonProps={{ disabled: !isValid }}
      okText="Mark Released"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false} // disable esc key to close modal
      destroyOnHidden
    >
      <Form
        form={form}
        size="small"
        layout="vertical"
        name="mark-release-package-released-form"
      >
        <Item
          label="Released At"
          name="releasedAt"
          initialValue={dayjs()}
          rules={[{ required: true, message: 'Released at is required' }]}
          extra={`The manifest for ${releasePackage.version} closes once this is recorded.`}
        >
          <DatePicker showTime style={{ width: '100%' }} />
        </Item>
      </Form>
    </Modal>
  )
}

export default MarkReleasePackageReleasedForm
