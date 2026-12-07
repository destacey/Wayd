import React from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type {
  FeatureFlagDto,
  FeatureFlagModuleDto,
} from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import FeatureFlagsPage from './page'

const mockToggle = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockRefetchFlags = vi.fn()
const mockRefetchModules = vi.fn()

interface QueryState {
  data?: unknown
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}
let mockFlags: QueryState
let mockModules: QueryState

const flag = {
  id: 3,
  name: 'roadmaps',
  displayName: 'Roadmaps',
  module: 'Planning',
  isModuleSwitch: false,
  isEnabled: false,
} as FeatureFlagDto

const planning = {
  code: 'Planning',
  name: 'Planning',
  order: 1,
} as FeatureFlagModuleDto

// Every permission held, so the switches are live.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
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

// The page itself, not its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: React.ComponentType<any>) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
}))

// The document title is not under test.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

// The two loads the test sets, and the toggle.
vi.mock(
  import('@/src/store/features/admin/feature-flags-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetFeatureFlagsQuery: () => ({
        ...mockFlags,
        refetch: mockRefetchFlags,
      }),
      useGetFeatureFlagModulesQuery: () => ({
        ...mockModules,
        refetch: mockRefetchModules,
      }),
      useToggleFeatureFlagMutation: () => [mockToggle],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/feature-flags-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/feature-flags-api')
    >),
  }),
)

const loaded = (data: unknown): QueryState => ({
  data,
  isLoading: false,
  isFetching: false,
})
const failed = (): QueryState => ({
  error: refused({ status: 500 }),
  isLoading: false,
  isFetching: false,
})

const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const FAILED = 'Failed to load the feature flags.'

describe('FeatureFlagsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockFlags = loaded([flag])
    mockModules = loaded([planning])
    mockToggle.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it.each([
    ['the flags', () => (mockFlags = failed()), mockRefetchFlags],
    ['the modules', () => (mockModules = failed()), mockRefetchModules],
  ])(
    'offers Retry, never an empty page, when %s fail to load',
    async (_, fail, refetch) => {
      // Arrange
      fail()
      render(<FeatureFlagsPage />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(screen.getByText(FAILED)).toBeInTheDocument()
      expect(screen.queryByText('No feature flags.')).not.toBeInTheDocument()
      expect(refetch).toHaveBeenCalledTimes(1)
    },
  )

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange — how RTK reports a refetch after a failure
    mockFlags = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    render(<FeatureFlagsPage />)

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('keeps the flags when a refresh fails', () => {
    // Arrange — a reload after a toggle, failing with the flags still held
    mockFlags = { ...loaded([flag]), error: refused({ status: 500 }) }

    // Act
    render(<FeatureFlagsPage />)

    // Assert
    expect(screen.getByRole('switch')).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('turns a flag on', async () => {
    // Arrange
    render(<FeatureFlagsPage />)

    // Act
    await userEvent.click(screen.getByRole('switch'))

    // Assert
    expect(mockToggle).toHaveBeenCalledWith({ id: 3, isEnabled: true })
    expect(mockSuccess).toHaveBeenCalledWith('Roadmaps turned on.')
  })

  it.each(failedSubmits('Could not turn Roadmaps on.'))(
    'says why a toggle failed: %s once',
    async (_, error, toast) => {
      // Arrange
      mockToggle.mockReturnValue(rejects(error))
      render(<FeatureFlagsPage />)

      // Act
      await userEvent.click(screen.getByRole('switch'))

      // Assert
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockSuccess).not.toHaveBeenCalled()
    },
  )
})
