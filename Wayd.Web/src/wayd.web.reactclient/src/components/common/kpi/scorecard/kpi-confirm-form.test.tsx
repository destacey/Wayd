import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import KpiConfirmForm from './kpi-confirm-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const renderForm = (onConfirm: () => Promise<unknown>) => {
  const onFormComplete = vi.fn()
  render(
    <KpiConfirmForm
      title="Delete Flow?"
      okText="Delete"
      onConfirm={onConfirm}
      successMessage="Category deleted."
      failureMessage="The category could not be deleted."
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    >
      No KPI has this category, so it can be deleted.
    </KpiConfirmForm>,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('KpiConfirmForm', () => {
  beforeEach(() => {
    mockSuccess.mockReset()
    mockError.mockReset()
  })

  it('makes the change, reports it and completes', async () => {
    // Arrange
    const onConfirm = vi.fn().mockResolvedValue(null)
    const { onFormComplete } = renderForm(onConfirm)

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(onConfirm).toHaveBeenCalledTimes(1)
    expect(mockSuccess).toHaveBeenCalledWith('Category deleted.')
  })

  it.each([
    ...failedSubmits('The category could not be deleted.'),
    // A dialog with no fields to mark shows the messages themselves.
    [
      "a 422 shows the server's message",
      refused({ status: 422, errors: { Id: ['Unknown category.'] } }),
      'Unknown category.',
    ],
  ])('stays open when the change fails: %s', async (_, error, shown) => {
    // Arrange
    const { onFormComplete } = renderForm(() => Promise.reject(error))

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
