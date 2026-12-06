import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreatePersonalAccessTokenForm from './create-personal-access-token-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockCreateToken = vi.fn()

// The hook asks only for a permission check; this form names none. Not spread from the real module, which would bind the hooks to the real useAuth.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form and its hook show.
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

// The real useModalForm, valid from the start because jsdom never refires Form.useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The create call alone; the form reads nothing else from the slice.
vi.mock(
  import('@/src/store/features/user-management/personal-access-tokens-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreatePersonalAccessTokenMutation: () => [mockCreateToken],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/personal-access-tokens-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/personal-access-tokens-api')
    >),
  }),
)

const succeeds = (token: string) =>
  mockCreateToken.mockReturnValue({
    unwrap: () =>
      Promise.resolve({
        id: 't-1',
        name: 'Reports',
        token,
        expiresAt: '2027-01-01T00:00:00Z',
        scope: 'Write',
      }),
  })

const fails = (error: unknown) =>
  mockCreateToken.mockReturnValue({ unwrap: () => Promise.reject(error) })

const renderForm = () => {
  const onFormCreate = vi.fn()
  const onFormCancel = vi.fn()
  render(
    <CreatePersonalAccessTokenForm
      onFormCreate={onFormCreate}
      onFormCancel={onFormCancel}
    />,
  )
  return { onFormCreate, onFormCancel }
}

const submit = async (name = 'Reports') => {
  await userEvent.type(screen.getByLabelText('Token Name'), name)
  await userEvent.click(screen.getByRole('button', { name: 'Create' }))
}

describe('CreatePersonalAccessTokenForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('starts on full access', () => {
    // Act
    renderForm()

    // Assert
    expect(screen.getByRole('radio', { name: /Full access/ })).toBeChecked()
  })

  it('creates a read-only token when read-only access is chosen', async () => {
    // Arrange
    succeeds('secret-value')
    renderForm()
    await userEvent.click(
      screen.getByRole('radio', { name: /Read-only access/ }),
    )

    // Act
    await submit()

    // Assert
    expect(mockCreateToken).toHaveBeenCalledWith(
      expect.objectContaining({ name: 'Reports', scope: 'Read' }),
    )
  })

  it('hands on the secret once when the token is created', async () => {
    // Arrange
    succeeds('secret-value')
    const { onFormCreate } = renderForm()

    // Act
    await submit()

    // Assert
    expect(onFormCreate).toHaveBeenCalledTimes(1)
    expect(onFormCreate).toHaveBeenCalledWith('secret-value')
    expect(mockError).not.toHaveBeenCalled()
  })

  it('marks the field a 422 names, hands on no secret and stays open', async () => {
    // Arrange
    fails(
      refused({
        status: 422,
        errors: { Name: ['You already have a token with this name.'] },
      }),
    )
    const { onFormCreate, onFormCancel } = renderForm()

    // Act
    await submit()

    // Assert
    expect(
      await screen.findByText('You already have a token with this name.'),
    ).toBeInTheDocument()
    expect(onFormCreate).not.toHaveBeenCalled()
    expect(onFormCancel).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it.each(
    failedSubmits(
      'An error occurred while creating the PAT. Please try again.',
    ),
  )('hands on no secret when the create fails: %s', async (_, error, toast) => {
    // Arrange
    fails(error)
    const { onFormCreate } = renderForm()

    // Act
    await submit()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormCreate).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })
})
