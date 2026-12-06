import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ChangeIntakeRequestAssigneeForm from './change-intake-request-assignee-form'

const mockError = vi.fn()

const mockHasPermissionClaim = vi.fn(() => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

let mockEmployeeId: string | null = 'e-me'

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await (
    await import('@/src/hooks/use-modal-form-test-utils')
  ).alwaysValidModalForm(importOriginal)),
  useLinkedEmployee: (() => ({
    employeeId: mockEmployeeId,
    hasLinkedEmployee: !!mockEmployeeId,
  })) as unknown as typeof import('@/src/hooks').useLinkedEmployee,
}))

const mockChangeAssignee = vi.fn()
const mockDesk = {
  id: 'd-1',
  key: 3,
  name: 'Product delivery',
  members: [
    { employee: { id: 'e-me', key: 1, name: 'Morgan Me' }, role: 'Agent' },
    { employee: { id: 'e-7', key: 7, name: 'Casey Agent' }, role: 'Admin' },
  ],
}
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useChangeIntakeRequestAssigneeMutation: () => [mockChangeAssignee],
      useGetIntakeDeskQuery: () => ({ data: mockDesk, isLoading: false }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/demand-management/demand-management-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/demand-management/demand-management-api')
    >),
  }),
)

const request = (assignee?: { id: string; name: string }) =>
  ({
    summary: {
      id: 'r-42',
      key: 42,
      desk: { id: 'd-1', key: 3, name: 'Product delivery' },
      assignee,
    },
    canChangeAssignee: true,
  }) as any

const renderForm = async (r = request()) =>
  await act(async () =>
    render(
      <ChangeIntakeRequestAssigneeForm
        request={r}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const save = () =>
  act(async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  })

describe('ChangeIntakeRequestAssigneeForm', () => {
  beforeEach(() => {
    mockEmployeeId = 'e-me'
    mockError.mockClear()
    mockChangeAssignee.mockReset()
    mockChangeAssignee.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('offers only the members of the request’s desk', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('combobox'))

    // Assert
    expect(await screen.findByTitle('Casey Agent')).toBeInTheDocument()
    expect(screen.getByTitle('Morgan Me')).toBeInTheDocument()
  })

  it('assigns the reader when they choose Assign to me', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Assign to me' }))
    await save()

    // Assert
    expect(mockChangeAssignee).toHaveBeenCalledWith({
      requestId: 'r-42',
      assigneeId: 'e-me',
    })
  })

  it('does not offer Assign to me to a reader who does not work the desk', async () => {
    // Arrange
    mockEmployeeId = 'e-outsider'

    // Act
    await renderForm()

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Assign to me' }),
    ).not.toBeInTheDocument()
  })

  it('names an assignee who has since left the desk', async () => {
    // Arrange / Act
    await renderForm(request({ id: 'e-gone', name: 'Jordan Former' }))

    // Assert
    expect(screen.getByTitle('Jordan Former')).toBeInTheDocument()
    expect(screen.queryByText('e-gone')).toBeNull()
  })

  it('unassigns when the assignee is cleared', async () => {
    // Arrange
    await renderForm(request({ id: 'e-7', name: 'Casey Agent' }))

    // Act
    await userEvent.click(document.querySelector('.ant-select-clear')!)
    await save()

    // Assert
    expect(mockChangeAssignee).toHaveBeenCalledWith({
      requestId: 'r-42',
      assigneeId: undefined,
    })
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockChangeAssignee.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { AssigneeId: ['That person no longer works the desk.'] },
          }),
        ),
    })
    await renderForm()
    await userEvent.click(screen.getByRole('button', { name: 'Assign to me' }))

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('That person no longer works the desk.'),
    ).toBeInTheDocument()
  })

  it.each(failedSubmits('Failed to change the assignee.'))(
    'stays open when the change fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockChangeAssignee.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })
      const onFormComplete = vi.fn()
      await act(async () =>
        render(
          <ChangeIntakeRequestAssigneeForm
            request={request()}
            onFormComplete={onFormComplete}
            onFormCancel={vi.fn()}
          />,
        ),
      )
      await userEvent.click(
        screen.getByRole('button', { name: 'Assign to me' }),
      )

      // Act
      await save()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
