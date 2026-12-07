import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { TenantMigrationCandidateDto } from '@/src/services/api/wayd.schemas'
import StageTenantMigrationForm from './stage-tenant-migration-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_claim: string) => true)
const stageBulkMigration = vi.fn()
const refetchCandidates = vi.fn()

let candidatesQuery: {
  data?: TenantMigrationCandidateDto[]
  error?: unknown
  isFetching?: boolean
}

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({
        error: mockError,
        success: mockSuccess,
        warning: vi.fn(),
      }),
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

// The candidates as the test sets them, and the staging mutation.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetTenantMigrationCandidatesQuery: () => ({
        isFetching: false,
        ...candidatesQuery,
        refetch: refetchCandidates,
      }),
      useStageBulkTenantMigrationMutation: () => [stageBulkMigration],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/oidc-providers-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/oidc-providers-api')
    >),
  }),
)

const candidate = (userId: string, firstName: string) =>
  ({
    userId,
    userName: `${firstName.toLowerCase()}@example.com`,
    email: `${firstName.toLowerCase()}@example.com`,
    firstName,
    lastName: 'Tester',
    isActive: true,
  }) as TenantMigrationCandidateDto

const renderForm = (onFormComplete = vi.fn(), onFormCancel = vi.fn()) =>
  render(
    <StageTenantMigrationForm
      providerId="p-7"
      allowedTenantIds={['tenant-old', 'tenant-new']}
      onFormComplete={onFormComplete}
      onFormCancel={onFormCancel}
    />,
  )

const choose = (placeholder: string, option: string) => {
  const select = screen
    .getByText(placeholder)
    .closest('.ant-select') as HTMLElement
  fireEvent.mouseDown(select.querySelector('input')!)
  const options = screen.getAllByTitle(option)
  fireEvent.click(options[options.length - 1])
}

/** Picks both tenants and selects the first candidate. */
const fillIn = async () => {
  choose('Select the tenant to migrate from', 'tenant-old')
  choose('Select the tenant to migrate to', 'tenant-new')
  const [, firstRow] = screen.getAllByRole('checkbox')
  await userEvent.click(firstRow)
}

const stageButton = () =>
  screen.getByRole('button', { name: /^Stage migration for/ })

const stage = () =>
  act(async () => {
    await userEvent.click(stageButton())
  })

describe('StageTenantMigrationForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockImplementation(() => true)
    candidatesQuery = {
      data: [candidate('u-1', 'Ada'), candidate('u-2', 'Bo')],
    }
    stageBulkMigration.mockReturnValue({
      unwrap: () => Promise.resolve({ stagedCount: 1, skipped: [] }),
    })
  })

  it('stages the selected users and closes', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)
    await fillIn()

    // Act
    await stage()

    // Assert
    expect(stageBulkMigration).toHaveBeenCalledWith({
      providerId: 'p-7',
      request: {
        sourceTenantId: 'tenant-old',
        targetTenantId: 'tenant-new',
        userIds: ['u-1'],
      },
    })
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('puts a 422 message under the control it names and stays open', async () => {
    // Arrange
    stageBulkMigration.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: {
              TargetTenantId: ['The target tenant is not allowed.'],
            },
          }),
        ),
    })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)
    await fillIn()

    // Act
    await stage()

    // Assert
    expect(
      await screen.findByText('The target tenant is not allowed.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while staging the migration.'),
  )(
    'says once why staging failed and stays open: %s',
    async (_, error, toast) => {
      // Arrange
      stageBulkMigration.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })
      const onFormComplete = vi.fn()
      renderForm(onFormComplete)
      await fillIn()

      // Act
      await stage()

      // Assert
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('keeps the candidates failure up, its Retry spinning, while a retry runs', () => {
    // Arrange
    candidatesQuery = { error: refused({ status: 500 }), isFetching: true }
    renderForm()

    // Act
    choose('Select the tenant to migrate from', 'tenant-old')

    // Assert
    expect(
      screen.getByText('Failed to load the users on this tenant.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('offers a retry, not an empty list, when the candidates fail to load', async () => {
    // Arrange
    candidatesQuery = { error: refused({ status: 500 }) }
    renderForm()
    choose('Select the tenant to migrate from', 'tenant-old')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the users on this tenant.'),
    ).toBeInTheDocument()
    expect(
      screen.queryByText(
        'No users on the selected source tenant without a pending migration.',
      ),
    ).not.toBeInTheDocument()
    expect(refetchCandidates).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['while the candidates reload', { isFetching: true }],
    ['after a reload of them failed', { error: refused({ status: 500 }) }],
  ])('holds the selection made %s', async (_, after) => {
    // Arrange — the selection was made from the list as it stood.
    const { rerender } = renderForm()
    await fillIn()
    expect(stageButton()).toBeEnabled()

    // Act
    candidatesQuery = { ...candidatesQuery, ...after }
    rerender(
      <StageTenantMigrationForm
        providerId="p-7"
        allowedTenantIds={['tenant-old', 'tenant-new']}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Assert
    expect(stageButton()).toBeDisabled()
  })

  it('does not open without permission to update users', () => {
    // Arrange
    mockHasPermissionClaim.mockImplementation(
      (claim) => claim !== 'Permissions.Users.Update',
    )
    const onFormCancel = vi.fn()

    // Act
    renderForm(vi.fn(), onFormCancel)

    // Assert
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(onFormCancel).toHaveBeenCalledTimes(1)
  })
})
