import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import AddWorkflowStatusForm from './add-workflow-status-form'

const mockAdd = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: mockSuccess }),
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

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The add call, so its result can be chosen.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useAddWorkflowStatusMutation: () => [mockAdd],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/status-workflows-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/status-workflows-api')
    >),
  }),
)

const resolves = (value: unknown = null) => ({
  unwrap: () => Promise.resolve(value),
})
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const onFormComplete = vi.fn()
const onFormCancel = vi.fn()

const fillAndAdd = async () => {
  await act(async () =>
    render(
      <AddWorkflowStatusForm
        workflowId="w-1"
        statuses={[]}
        aliases={[]}
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )
  await userEvent.type(screen.getByLabelText('Name'), 'Ready')
  await userEvent.click(screen.getByLabelText('Category'))
  const options = await screen.findAllByTitle('Active')
  await userEvent.click(options[options.length - 1])
  await userEvent.click(screen.getByRole('button', { name: 'Add' }))
}

describe('AddWorkflowStatusForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockAdd.mockReturnValue(resolves('s-1'))
  })

  it('adds the status and closes', async () => {
    // Arrange / Act
    await fillAndAdd()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockAdd).toHaveBeenCalledWith({
      workflowId: 'w-1',
      request: expect.objectContaining({ name: 'Ready', category: 'Active' }),
    })
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockAdd.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: { Name: ['The name is already used.'] },
        }),
      ),
    )

    // Act
    await fillAndAdd()

    // Assert
    expect(
      await screen.findByText('The name is already used.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while adding the status. Please try again.',
    ),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockAdd.mockReturnValue(rejects(error))

    // Act
    await fillAndAdd()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
