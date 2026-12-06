import React from 'react'
import { render } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import RoleListPage from './page'

const mockError = vi.fn()

// The page is rendered bare; authorization has suites of its own.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authorizePage: (Component: React.ComponentType<any>) => Component,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/hoc'), unknown>
  > as unknown as Partial<typeof import('@/src/components/hoc')>),
}))

// A reader with no permission to change roles.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasClaim: () => false, user: undefined }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the page shows.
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

// The grid has suites of its own; here only the page's error matters.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      WaydGrid: () => <div data-testid="roles-grid" />,
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/wayd-grid'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/wayd-grid')
    >),
  }),
)

let mockRolesError: unknown
// The roles list, failed or empty.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetRolesQuery: () => ({
        data: undefined,
        isLoading: false,
        error: mockRolesError,
        refetch: vi.fn(),
      }),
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

describe('RoleListPage', () => {
  beforeEach(() => {
    mockRolesError = undefined
    mockError.mockClear()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load roles.',
    ],
  ])('says why the list failed to load: %s', (_, error, shown) => {
    // Arrange
    mockRolesError = error

    // Act
    render(<RoleListPage />)

    // Assert
    expect(mockError).toHaveBeenCalledWith(shown)
  })

  it('shows no error for a list that loaded', () => {
    // Act
    render(<RoleListPage />)

    // Assert
    expect(mockError).not.toHaveBeenCalled()
  })
})
