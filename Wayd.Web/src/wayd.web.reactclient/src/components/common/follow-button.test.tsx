import { act, fireEvent, render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import FollowButton from './follow-button'

const mockUseFeatureFlag = vi.fn()
// The flag decides whether the button exists at all.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    useFeatureFlag: (name: string) => mockUseFeatureFlag(name),
  } satisfies Partial<
    Record<keyof typeof import('@/src/hooks'), unknown>
  > as unknown as Partial<typeof import('@/src/hooks')>),
}))

const mockUseAuth = vi.fn()
// Only whether the account is linked to an employee matters here.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => mockUseAuth(),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

const mockMessageError = vi.fn()
// The toast is what the person is told, so the test reads it.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockMessageError }),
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

const mockUseGetFollowStatusQuery = vi.fn()
const mockFollow = vi.fn()
const mockUnfollow = vi.fn()
// The status and the follow calls are the boundary; no request leaves the test.
vi.mock(
  import('@/src/store/features/common/follows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetFollowStatusQuery: (...args: unknown[]) =>
        mockUseGetFollowStatusQuery(...args),
      useFollowMutation: () => [mockFollow, { isLoading: false }],
      useUnfollowMutation: () => [mockUnfollow, { isLoading: false }],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/follows-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/follows-api')
    >),
  }),
)

const target = { ownerType: 'ppm.project' as const, ownerId: 'project-1' }

const statusQuery = (overrides: Record<string, unknown> = {}) => ({
  data: { isFollowing: false },
  isLoading: false,
  isFetching: false,
  refetch: vi.fn(),
  ...overrides,
})

const succeeds = () => ({ unwrap: () => Promise.resolve() })
const fails = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

describe('FollowButton', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUseFeatureFlag.mockReturnValue({ isEnabled: true, isLoading: false })
    mockUseAuth.mockReturnValue({ user: { employeeId: 'employee-1' } })
    mockUseGetFollowStatusQuery.mockReturnValue(statusQuery())
    mockFollow.mockReturnValue(succeeds())
    mockUnfollow.mockReturnValue(succeeds())
  })

  it('follows the record when the person does not follow it', async () => {
    // Arrange
    render(<FollowButton {...target} />)
    const button = screen.getByRole('button', { name: 'Follow' })

    // Act
    await act(async () => {
      fireEvent.click(button)
    })

    // Assert
    expect(button).not.toHaveTextContent('Follow')
    expect(button).toHaveAttribute('aria-pressed', 'false')
    expect(mockFollow).toHaveBeenCalledWith(target)
    expect(mockUnfollow).not.toHaveBeenCalled()
    expect(mockMessageError).not.toHaveBeenCalled()
  })

  it('stops following when the person already follows the record', async () => {
    // Arrange
    mockUseGetFollowStatusQuery.mockReturnValue(
      statusQuery({ data: { isFollowing: true } }),
    )
    render(<FollowButton {...target} />)
    const button = screen.getByRole('button', { name: 'Follow' })

    // Act
    await act(async () => {
      fireEvent.click(button)
    })

    // Assert
    expect(button).toHaveAttribute('aria-pressed', 'true')
    expect(mockUnfollow).toHaveBeenCalledWith(target)
    expect(mockFollow).not.toHaveBeenCalled()
  })

  it.each([
    [false, 'Follow this to keep it in your Following list.'],
    [true, 'You follow this. Click to stop following.'],
  ])(
    'explains itself in a tooltip on hover when following is %s',
    async (isFollowing, tooltip) => {
      // Arrange
      mockUseGetFollowStatusQuery.mockReturnValue(
        statusQuery({ data: { isFollowing } }),
      )
      render(<FollowButton {...target} />)

      // Act
      fireEvent.mouseEnter(screen.getByRole('button', { name: 'Follow' }))

      // Assert
      expect(await screen.findByText(tooltip)).toBeInTheDocument()
    },
  )

  it.each([
    [
      'a 400 shows its detail',
      false,
      refused({ status: 400, detail: 'Your account is not linked.' }),
      'Your account is not linked.',
    ],
    [
      'a 500 on follow shows the fallback',
      false,
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Could not follow this record.',
    ],
    [
      'a 500 on unfollow shows the fallback',
      true,
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Could not stop following this record.',
    ],
  ])(
    'says once why the change failed: %s',
    async (_, isFollowing, error, shown) => {
      // Arrange
      mockUseGetFollowStatusQuery.mockReturnValue(
        statusQuery({ data: { isFollowing } }),
      )
      mockFollow.mockReturnValue(fails(error))
      mockUnfollow.mockReturnValue(fails(error))
      render(<FollowButton {...target} />)

      // Act
      await act(async () => {
        fireEvent.click(screen.getByRole('button', { name: 'Follow' }))
      })

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(shown)
      expect(mockMessageError).toHaveBeenCalledTimes(1)
    },
  )

  it('renders nothing and asks nothing while the following flag is off', () => {
    // Arrange
    mockUseFeatureFlag.mockReturnValue({ isEnabled: false, isLoading: false })

    // Act
    const { container } = render(<FollowButton {...target} />)

    // Assert
    expect(mockUseFeatureFlag).toHaveBeenCalledWith('following')
    expect(container).toBeEmptyDOMElement()
    expect(mockUseGetFollowStatusQuery).toHaveBeenCalledWith(target, {
      skip: true,
    })
  })

  it('renders nothing for an account with no employee', () => {
    // Arrange
    mockUseAuth.mockReturnValue({ user: { employeeId: null } })

    // Act
    const { container } = render(<FollowButton {...target} />)

    // Assert
    expect(container).toBeEmptyDOMElement()
    expect(mockUseGetFollowStatusQuery).toHaveBeenCalledWith(target, {
      skip: true,
    })
  })

  it('renders nothing when the record cannot be read', () => {
    // Arrange
    mockUseGetFollowStatusQuery.mockReturnValue(
      statusQuery({ data: undefined, error: refused({ status: 404 }) }),
    )

    // Act
    const { container } = render(<FollowButton {...target} />)

    // Assert
    expect(container).toBeEmptyDOMElement()
  })

  it('holds its place, disabled, while the status loads', () => {
    // Arrange
    mockUseGetFollowStatusQuery.mockReturnValue(
      statusQuery({ data: undefined, isLoading: true, isFetching: true }),
    )

    // Act
    render(<FollowButton {...target} />)

    // Assert
    expect(screen.getByRole('button', { name: /follow/i })).toBeDisabled()
  })

  it('offers to try again when the status fails for another reason', async () => {
    // Arrange
    const query = statusQuery({
      data: undefined,
      error: refused({ status: 500 }),
    })
    mockUseGetFollowStatusQuery.mockReturnValue(query)
    render(<FollowButton {...target} />)
    const button = screen.getByRole('button', { name: 'Follow' })

    // Act
    fireEvent.mouseEnter(button)
    await act(async () => {
      fireEvent.click(button)
    })

    // Assert
    expect(button).toBeEnabled()
    expect(
      await screen.findByText(
        'Could not load whether you follow this. Click to try again.',
      ),
    ).toBeInTheDocument()
    expect(query.refetch).toHaveBeenCalled()
    expect(mockFollow).not.toHaveBeenCalled()
  })

  it('spins while that retry runs', () => {
    // Arrange
    mockUseGetFollowStatusQuery.mockReturnValue(
      statusQuery({
        data: undefined,
        isLoading: true,
        isFetching: true,
        error: refused({ status: 500 }),
      }),
    )

    // Act
    render(<FollowButton {...target} />)

    // Assert
    expect(screen.getByRole('button', { name: 'Follow' })).toHaveClass(
      'ant-btn-loading',
    )
  })
})
