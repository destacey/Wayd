import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { PersonalAccessTokenDto } from '@/src/services/api/wayd.schemas'
import { asInstant } from '@/src/utils/instant'
import EditPersonalAccessTokenForm from './edit-personal-access-token-form'

const mockError = vi.fn()
const mockUpdateToken = vi.fn()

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

// The real useModalForm, valid from the start because jsdom never refires Form.useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The update call alone; the form reads nothing else from the slice.
vi.mock(
  import('@/src/store/features/user-management/personal-access-tokens-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdatePersonalAccessTokenMutation: () => [mockUpdateToken],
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

const token = {
  id: 't-7',
  name: 'Reports',
  expiresAt: asInstant('2027-06-01T00:00:00Z'),
} as PersonalAccessTokenDto

const renderForm = () => {
  const onFormUpdate = vi.fn()
  render(
    <EditPersonalAccessTokenForm
      token={token}
      onFormUpdate={onFormUpdate}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormUpdate }
}

const save = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
}

describe('EditPersonalAccessTokenForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('saves the token and closes', async () => {
    // Arrange
    mockUpdateToken.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const { onFormUpdate } = renderForm()

    // Act
    await save()

    // Assert
    expect(mockUpdateToken).toHaveBeenCalledWith(
      expect.objectContaining({
        id: 't-7',
        request: expect.objectContaining({ name: 'Reports' }),
      }),
    )
    expect(onFormUpdate).toHaveBeenCalledTimes(1)
    expect(mockError).not.toHaveBeenCalled()
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockUpdateToken.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['You already have a token with this name.'] },
          }),
        ),
    })
    const { onFormUpdate } = renderForm()

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('You already have a token with this name.'),
    ).toBeInTheDocument()
    expect(onFormUpdate).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the PAT. Please try again.',
    ),
  )('shows one toast when the save fails: %s', async (_, error, toast) => {
    // Arrange
    mockUpdateToken.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormUpdate } = renderForm()

    // Act
    await save()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormUpdate).not.toHaveBeenCalled()
  })
})
