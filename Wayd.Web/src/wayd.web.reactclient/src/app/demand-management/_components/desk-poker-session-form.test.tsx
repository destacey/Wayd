import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import DeskPokerSessionForm from './desk-poker-session-form'

const mockError = vi.fn()
const mockStart = vi.fn()
const mockAdd = vi.fn()

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

// Only the toasts the form shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useStartIntakeDeskPokerSessionMutation: (() => [
      mockStart,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useStartIntakeDeskPokerSessionMutation,
    useAddIntakeRequestsToPokerSessionMutation: (() => [
      mockAdd,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useAddIntakeRequestsToPokerSessionMutation,
    useGetIntakeRequestsQuery: (() => ({
      data: [{ id: 'r-1', key: 7, title: 'New laptop' }],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useGetIntakeRequestsQuery,
  }),
)

const desk = { id: 'd-1', name: 'IT' }

const renderForm = async (session?: { id: string }) => {
  const onFormComplete = vi.fn()
  await act(async () =>
    render(
      <DeskPokerSessionForm
        desk={desk}
        session={session}
        initialRequestIds={['r-1']}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )
  return { onFormComplete }
}

const startSession = async () => {
  await userEvent.type(screen.getByLabelText('Name'), 'Sprint 12 sizing')
  await act(async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Start' }))
  })
}

const addRequests = () =>
  act(async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))
  })

describe('DeskPokerSessionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockStart.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 's-1', key: 3 }),
    })
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('starts a session with the chosen requests and hands it back', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()

    // Act
    await startSession()

    // Assert
    expect(mockStart).toHaveBeenCalledWith({
      deskId: 'd-1',
      name: 'Sprint 12 sizing',
      requestIds: ['r-1'],
    })
    await waitFor(() =>
      expect(onFormComplete).toHaveBeenCalledWith({ id: 's-1', key: 3 }),
    )
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockStart.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['A session with this name is running.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await startSession()

    // Assert
    expect(
      await screen.findByText('A session with this name is running.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(failedSubmits('Failed to start the session.'))(
    'stays open when the session fails to start: %s',
    async (_, error, shown) => {
      // Arrange
      mockStart.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onFormComplete } = await renderForm()

      // Act
      await startSession()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it.each(failedSubmits('Failed to add the requests.'))(
    'stays open when the requests fail to be added: %s',
    async (_, error, shown) => {
      // Arrange
      mockAdd.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onFormComplete } = await renderForm({ id: 's-1' })

      // Act
      await addRequests()

      // Assert
      expect(mockAdd).toHaveBeenCalledWith({
        deskId: 'd-1',
        sessionId: 's-1',
        requestIds: ['r-1'],
      })
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
