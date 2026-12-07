import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import WorkflowSchemeForm from './workflow-scheme-form'

const mockUpdate = vi.fn()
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

// The owner types and workflows the create mode offers.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetWorkflowOwnerTypesQuery: () => ({ data: [], isLoading: false }),
      useGetStatusWorkflowsQuery: () => ({ data: [], isLoading: false }),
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

// The save calls, so each one's result can be chosen.
vi.mock(
  import('@/src/store/features/common/workflow-schemes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateWorkflowSchemeMutation: () => [mockUpdate],
      useCreateWorkflowSchemeMutation: () => [vi.fn()],
      useCloneWorkflowSchemeMutation: () => [vi.fn()],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/workflow-schemes-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/workflow-schemes-api')
    >),
  }),
)

const resolves = (value: unknown = null) => ({
  unwrap: () => Promise.resolve(value),
})
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const onFormComplete = vi.fn()
const onFormCancel = vi.fn()

const scheme = { id: 's-1', name: 'Engineering', description: 'For requests' }

const renameAndSave = async () => {
  await act(async () =>
    render(
      <WorkflowSchemeForm
        mode={{ kind: 'edit', scheme }}
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )
  const name = screen.getByLabelText('Name')
  await userEvent.clear(name)
  await userEvent.type(name, 'Triage')
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
}

describe('WorkflowSchemeForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockUpdate.mockReturnValue(resolves(null))
  })

  it('saves the scheme and closes', async () => {
    // Arrange / Act
    await renameAndSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockUpdate).toHaveBeenCalledWith({
      id: 's-1',
      request: { name: 'Triage', description: 'For requests' },
    })
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockUpdate.mockReturnValue(
      rejects(
        refused({
          status: 422,
          errors: { Name: ['The name is already used.'] },
        }),
      ),
    )

    // Act
    await renameAndSave()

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
      'An error occurred while saving the workflow scheme. Please try again.',
    ),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockUpdate.mockReturnValue(rejects(error))

    // Act
    await renameAndSave()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
