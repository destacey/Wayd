import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreateStatusWorkflowForm from './create-status-workflow-form'

const mockCreate = vi.fn()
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

// The create call, and the owner types the form offers.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreateStatusWorkflowMutation: () => [mockCreate],
      useGetWorkflowOwnerTypesQuery: () => ({
        data: [{ key: 'IntakeRequest', displayName: 'Intake Request' }],
        isLoading: false,
      }),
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

const fillAndCreate = async () => {
  await act(async () =>
    render(
      <CreateStatusWorkflowForm
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )
  await userEvent.type(screen.getByLabelText('Name'), 'Intake')
  await userEvent.click(screen.getByLabelText('Owner Type'))
  const options = await screen.findAllByTitle('Intake Request')
  await userEvent.click(options[options.length - 1])
  await userEvent.click(screen.getByRole('button', { name: 'Create' }))
}

describe('CreateStatusWorkflowForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockCreate.mockReturnValue(resolves('w-1'))
  })

  it('creates the workflow and closes', async () => {
    // Arrange / Act
    await fillAndCreate()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({ name: 'Intake', ownerType: 'IntakeRequest' }),
    )
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockCreate.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: { Name: ['The name is already used.'] },
        }),
      ),
    )

    // Act
    await fillAndCreate()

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
      'An error occurred while creating the status workflow. Please try again.',
    ),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockCreate.mockReturnValue(rejects(error))

    // Act
    await fillAndCreate()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
