import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import DeleteEmployeeForm from './delete-employee-form'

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

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    // Only the employee the form names; the rest of the query result is unused.
    useGetEmployeeQuery: (() => ({
      data: { id: 'employee-1', key: 7, displayName: 'Ada Lovelace' },
    })) as unknown as typeof import('@/src/store/features/organizations/employee-api').useGetEmployeeQuery,
    useDeleteEmployeeMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/organizations/employee-api').useDeleteEmployeeMutation,
  }),
)

/** A mutation call's result, as RTK Query returns it: awaitable or unwrappable. */
const settled = (outcome: { data: null } | { error: unknown }) => {
  const unwrap = () =>
    'error' in outcome
      ? Promise.reject(outcome.error)
      : Promise.resolve(outcome.data)
  return Object.assign(Promise.resolve(outcome), { unwrap })
}

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/organization/employees/employee-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteEmployeeForm
      employeeKey={7}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteEmployeeForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the employee and completes', async () => {
    // Arrange
    mockDelete.mockReturnValue(settled({ data: null }))
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith('employee-1')
    expect(mockSuccess).toHaveBeenCalledWith('Successfully deleted Employee.')
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'An employee with a user account cannot be deleted.'),
      'An employee with a user account cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the employee.',
    ],
  ])(
    'stays open instead of claiming success when the delete fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockDelete.mockReturnValue(settled({ error }))
      const { onFormComplete } = renderForm()

      // Act
      await confirm()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
