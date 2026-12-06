import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import ActiveTenantMigrations from './active-tenant-migrations'

const mockRefetch = vi.fn()
let mockQuery: { data?: unknown[]; error?: unknown; isFetching?: boolean }

// The pending migrations as the test sets them.
vi.mock(
  import('@/src/store/features/user-management/oidc-providers-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetPendingTenantMigrationsQuery: (() => ({
      isLoading: false,
      isFetching: false,
      ...mockQuery,
      refetch: mockRefetch,
    })) as unknown as typeof import('@/src/store/features/user-management/oidc-providers-api').useGetPendingTenantMigrationsQuery,
  }),
)

describe('ActiveTenantMigrations', () => {
  beforeEach(() => {
    mockRefetch.mockClear()
    mockQuery = { data: [] }
  })

  it('says none are in progress when the list is empty', () => {
    // Arrange / Act
    render(<ActiveTenantMigrations providerId="p-7" />)

    // Assert
    expect(
      screen.getByText('No tenant migrations are currently in progress.'),
    ).toBeInTheDocument()
  })

  it('offers a retry, not an empty list, when the migrations fail to load', async () => {
    // Arrange
    mockQuery = { error: refused({ status: 500 }) }
    render(<ActiveTenantMigrations providerId="p-7" />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the tenant migrations'),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('No tenant migrations are currently in progress.'),
    ).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('shows no failure while a retry runs', () => {
    // Arrange
    mockQuery = { error: refused({ status: 500 }), isFetching: true }

    // Act
    render(<ActiveTenantMigrations providerId="p-7" />)

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })
})
