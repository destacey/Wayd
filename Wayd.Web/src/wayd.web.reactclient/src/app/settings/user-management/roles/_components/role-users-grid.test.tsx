import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import RoleUsersGrid from './role-users-grid'

// The grid has suites of its own; here only whether the page shows it.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      WaydGrid: () => <div>Role users grid</div>,
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/wayd-grid'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/wayd-grid')
    >),
  }),
)

const mockRoleUsersQuery = vi.fn()
// The role's members, loaded or failed.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetRoleUsersQuery: () => mockRoleUsersQuery(),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/roles-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/roles-api')
    >),
  }),
)

describe('RoleUsersGrid', () => {
  it("shows the role's users", () => {
    // Arrange
    mockRoleUsersQuery.mockReturnValue({ data: [], isLoading: false })

    // Act
    render(<RoleUsersGrid roleId="r-3" />)

    // Assert
    expect(screen.getByText('Role users grid')).toBeInTheDocument()
  })

  it('offers a retry when they fail to load, rather than an empty grid', async () => {
    // Arrange
    const refetch = vi.fn()
    mockRoleUsersQuery.mockReturnValue({
      data: undefined,
      isLoading: false,
      isFetching: false,
      error: refused({ status: 500 }),
      refetch,
    })
    render(<RoleUsersGrid roleId="r-3" />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.queryByText('Role users grid')).not.toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
  })
})
