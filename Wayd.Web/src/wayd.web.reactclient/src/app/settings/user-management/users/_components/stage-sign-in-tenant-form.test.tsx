import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import StageSignInTenantForm from './stage-sign-in-tenant-form'

const mockError = vi.fn()

// Only the toasts the form shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ success: vi.fn(), error: mockError }),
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

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockStageSignInTenant = vi.fn()
const mockUseGetEntraTenantIdsQuery = vi.fn()
const onFormComplete = vi.fn()
// The change the form submits and the tenants it offers.
vi.mock(
  import('@/src/store/features/user-management/users-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useStageSignInTenantMutation: () => [mockStageSignInTenant],
      useGetEntraTenantIdsQuery: () => mockUseGetEntraTenantIdsQuery(),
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

const renderForm = (currentTenantId?: string) =>
  render(
    <StageSignInTenantForm
      userId="user-1"
      userName="Morgan Lee"
      currentTenantId={currentTenantId}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

const arrangeTenants = (tenantIds: string[]) =>
  mockUseGetEntraTenantIdsQuery.mockReturnValue({
    data: tenantIds,
    isLoading: false,
  })

describe('StageSignInTenantForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockStageSignInTenant.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
  })

  it('stages the only allowed tenant without asking for one', async () => {
    // Arrange
    arrangeTenants(['tenant-a'])
    const user = userEvent.setup()
    renderForm()
    expect(await screen.findByText('tenant-a')).toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()

    // Act
    await user.click(screen.getByRole('button', { name: 'Set Tenant' }))

    // Assert
    await waitFor(() =>
      expect(mockStageSignInTenant).toHaveBeenCalledWith({
        userId: 'user-1',
        tenantId: undefined,
      }),
    )
  })

  it('asks for the tenant when the Entra provider allows several', async () => {
    // Arrange
    arrangeTenants(['tenant-a', 'tenant-b'])

    // Act
    renderForm()

    // Assert
    expect(await screen.findByRole('combobox')).toBeInTheDocument()
  })

  it('submits the staged tenant already chosen when replacing it', async () => {
    // Arrange — the current tenant pre-selects, so resubmitting keeps it.
    arrangeTenants(['tenant-a', 'tenant-b'])
    const user = userEvent.setup()
    renderForm('tenant-b')
    await screen.findByRole('combobox')

    // Act
    await user.click(screen.getByRole('button', { name: 'Set Tenant' }))

    // Assert
    await waitFor(() =>
      expect(mockStageSignInTenant).toHaveBeenCalledWith({
        userId: 'user-1',
        tenantId: 'tenant-b',
      }),
    )
  })

  it('blocks submitting until the tenants have loaded', async () => {
    // Arrange — submitting now would send no tenant, which a multi-tenant provider rejects.
    mockUseGetEntraTenantIdsQuery.mockReturnValue({
      data: undefined,
      isLoading: true,
    })

    // Act
    renderForm()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Set Tenant' }),
    ).toBeDisabled()
  })

  it('warns and blocks submitting when Microsoft Entra ID is not configured', async () => {
    // Arrange
    arrangeTenants([])

    // Act
    renderForm()

    // Assert
    expect(
      await screen.findByText(/Microsoft Entra ID isn't configured/),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Set Tenant' })).toBeDisabled()
  })

  it('marks the tenant a 422 names and stays open', async () => {
    // Arrange
    arrangeTenants(['tenant-a', 'tenant-b'])
    mockStageSignInTenant.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { TenantId: ['The tenant is not allowed.'] },
          }),
        ),
    })
    await act(async () => renderForm('tenant-b'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Set Tenant' }))

    // Assert
    expect(
      await screen.findByText('The tenant is not allowed.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An unexpected error occurred while setting the sign-in tenant.',
    ),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    arrangeTenants(['tenant-a'])
    mockStageSignInTenant.mockReturnValue({
      unwrap: () => Promise.reject(error),
    })
    await act(async () => renderForm())

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Set Tenant' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledTimes(1))
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
