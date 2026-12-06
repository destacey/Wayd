import { render } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import AccountProfilePage from './page'

const mockError = vi.fn()
let mockProfileError: unknown

// A signed-in local user; the page reads nothing else from the auth context.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  ...({
    default: () => ({
      user: { username: 'ada' },
      isLoading: false,
      authMethod: 'local',
    }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the error toast the page shows.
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

// The profile query alone, failing as each test sets.
vi.mock(
  import('@/src/store/features/user-management/profile-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetProfileQuery: () => ({
        data: undefined,
        isLoading: false,
        error: mockProfileError,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/profile-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/profile-api')
    >),
  }),
)

// The profile tab's own content; the other tabs are not opened.
vi.mock(import('./profile-form'), () => ({
  default: () => <div>Profile</div>,
}))

describe('AccountProfilePage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockProfileError = undefined
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'Your account is not set up.' }),
      'Your account is not set up.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load user profile.',
    ],
  ])('says why the profile failed to load: %s', (_, error, shown) => {
    // Arrange
    mockProfileError = error

    // Act
    render(<AccountProfilePage />)

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(shown)
  })
})
