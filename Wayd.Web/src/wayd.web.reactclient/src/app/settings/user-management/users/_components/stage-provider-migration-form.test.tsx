import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import StageProviderMigrationForm from './stage-provider-migration-form'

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

const mockStage = vi.fn()
// The change the form submits.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useStageProviderMigrationMutation: () => [mockStage],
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

// The enabled providers: the user's own and one to move to.
vi.mock(
  import('@/src/store/features/common/auth-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetAuthProvidersQuery: () => ({
        data: {
          oidc: [
            { name: 'entra', displayName: 'Contoso Entra' },
            { name: 'okta', displayName: 'Okta' },
          ],
        },
        isLoading: false,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/auth-providers-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/auth-providers-api')
    >),
  }),
)

const onFormComplete = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <StageProviderMigrationForm
        userId="u-7"
        userName="Ada Lovelace"
        currentLoginProvider="entra"
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const chooseOktaAndStage = async () => {
  await userEvent.click(screen.getByRole('combobox'))
  await userEvent.click(await screen.findByTitle('Okta'))
  await userEvent.click(screen.getByRole('button', { name: 'Stage Migration' }))
}

describe('StageProviderMigrationForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockStage.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('stages the move to the chosen provider and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await chooseOktaAndStage()

    // Assert
    expect(mockStage).toHaveBeenCalledWith({
      userId: 'u-7',
      targetProviderId: 'okta',
    })
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('marks the provider a 422 names and stays open', async () => {
    // Arrange
    mockStage.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { TargetProviderId: ['The provider is disabled.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await chooseOktaAndStage()

    // Assert
    expect(
      await screen.findByText('The provider is disabled.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while staging the migration.'),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockStage.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await chooseOktaAndStage()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
