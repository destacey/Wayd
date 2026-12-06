import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ConvertToLocalAccountForm from './convert-to-local-account-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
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

const mockConvert = vi.fn()
// The change the form submits.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useConvertToLocalAccountMutation: () => [mockConvert],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/users-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/users-api')
    >),
  }),
)

const onFormComplete = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <ConvertToLocalAccountForm
        userId="u-7"
        userName="Ada Lovelace"
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const fillAndSubmit = async () => {
  await userEvent.type(
    screen.getByLabelText('Temporary Password'),
    'correct-horse-1',
  )
  await userEvent.type(
    screen.getByLabelText('Confirm Password'),
    'correct-horse-1',
  )
  await userEvent.click(
    screen.getByRole('button', { name: 'Convert to Local Account' }),
  )
}

describe('ConvertToLocalAccountForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockConvert.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('sends the new password for the user and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await fillAndSubmit()

    // Assert
    expect(mockConvert).toHaveBeenCalledWith({
      userId: 'u-7',
      newPassword: 'correct-horse-1',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'User converted to a local account. They must change their password on next login.',
    )
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('marks the password field a 422 names and stays open', async () => {
    // Arrange
    mockConvert.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { NewPassword: ['Passwords must have a digit.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await fillAndSubmit()

    // Assert
    expect(
      await screen.findByText('Passwords must have a digit.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An unexpected error occurred while converting to a local account.',
    ),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockConvert.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await fillAndSubmit()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('does not open without Users.Update', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Users.Update',
    )
    expect(
      screen.queryByRole('button', { name: 'Convert to Local Account' }),
    ).not.toBeInTheDocument()
    mockHasPermissionClaim.mockReturnValue(true)
  })
})
