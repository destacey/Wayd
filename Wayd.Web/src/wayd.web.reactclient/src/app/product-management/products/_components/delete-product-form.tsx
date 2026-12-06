'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import { useConfirmModal } from '@/src/hooks'
import { ProductDto } from '@/src/services/api/wayd.schemas'
import { useDeleteProductMutation } from '@/src/store/features/product-management/products-api'
import { Alert, Modal, Typography } from 'antd'

export interface DeleteProductFormProps {
  product: ProductDto
  onFormComplete: () => void
  onFormCancel: () => void
}

/**
 * Confirms deleting a product.
 *
 * The API refuses a product that still has children or releases, so the failure
 * message is shown rather than the button being pre-disabled: this page does not
 * load either count, and guessing would either block a valid delete or promise
 * one that will fail.
 */
const DeleteProductForm = ({
  product,
  onFormComplete,
  onFormCancel,
}: DeleteProductFormProps) => {
  const messageApi = useMessage()

  const [deleteProduct] = useDeleteProductMutation()

  const { isOpen, isSaving, handleOk, handleCancel } = useConfirmModal({
    onSubmit: async () => {
      await deleteProduct(product.id).unwrap()
      messageApi.success('Product deleted successfully.')
      return true
    },
    onComplete: onFormComplete,
    onCancel: onFormCancel,
    errorMessage:
      'An error occurred while deleting the product. Please try again.',
    permission: 'Permissions.Products.Delete',
  })

  return (
    <Modal
      title="Delete Product"
      open={isOpen}
      onOk={handleOk}
      okText="Delete"
      okType="danger"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false} // disable esc key to close modal
      destroyOnHidden
    >
      <>
        <Typography.Paragraph>
          Delete product{' '}
          <Typography.Text strong>{product.name}</Typography.Text>?
        </Typography.Paragraph>
        <Alert
          type="warning"
          showIcon
          title="This cannot be undone"
          description="Its tags, team links and status history are removed too."
        />
        <Typography.Paragraph
          type="secondary"
          style={{ marginTop: 12, marginBottom: 0 }}
        >
          Set its status to Retired instead to keep it.
        </Typography.Paragraph>
      </>
    </Modal>
  )
}

export default DeleteProductForm
