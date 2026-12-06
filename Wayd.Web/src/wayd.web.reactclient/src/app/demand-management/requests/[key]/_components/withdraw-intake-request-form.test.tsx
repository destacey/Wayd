import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import WithdrawIntakeRequestForm from './withdraw-intake-request-form'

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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockWithdraw = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useWithdrawIntakeRequestMutation: () => [mockWithdraw],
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

const request = {
  summary: { id: 'r-42', key: 42, desk: { id: 'd-it', key: 1, name: 'IT' } },
  canWithdraw: true,
} as any

const renderForm = async (onFormComplete = vi.fn()) =>
  await act(async () =>
    render(
      <WithdrawIntakeRequestForm
        request={request}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const submit = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Withdraw' }))
}

describe('WithdrawIntakeRequestForm', () => {
  beforeEach(() => {
    mockWithdraw.mockReset()
    mockError.mockClear()
    mockWithdraw.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('withdraws with no note', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)

    // Act
    await submit()

    // Assert
    expect(mockWithdraw).toHaveBeenCalledWith({
      requestId: 'r-42',
      note: undefined,
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('withdraws with the note for the desk', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(
      screen.getByRole('textbox', { name: 'Note' }),
      ' Solved it another way ',
    )

    // Act
    await submit()

    // Assert
    expect(mockWithdraw).toHaveBeenCalledWith({
      requestId: 'r-42',
      note: 'Solved it another way',
    })
  })

  it('names the desk the request is withdrawn from', async () => {
    // Act
    await renderForm()

    // Assert
    expect(screen.getByText(/tells the IT desk/)).toBeInTheDocument()
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockWithdraw.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({ status: 422, errors: { Note: ['The note is too long.'] } }),
        ),
    })
    await renderForm()

    // Act
    await act(async () => {
      await userEvent.click(screen.getByRole('button', { name: 'Withdraw' }))
    })

    // Assert
    expect(await screen.findByText('The note is too long.')).toBeInTheDocument()
  })

  it.each(failedSubmits('Failed to withdraw the request.'))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockWithdraw.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await act(async () => {
        await userEvent.click(screen.getByRole('button', { name: 'Withdraw' }))
      })

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
