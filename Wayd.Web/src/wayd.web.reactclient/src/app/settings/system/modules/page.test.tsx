import React from 'react'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ModuleDto } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import ModulesPage from './page'

const mockSuccess = vi.fn()
const mockError = vi.fn()
const mockRefetch = vi.fn()
const mockSetState = vi.fn()

vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the page shows; the rest of the message API is unused.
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

// The activity log has its own tests.
vi.mock(
  import('@/src/components/common/activities'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      ActivityLogExportButton: () => null,
      ActivityLogTimeline: () => null,
      useActivityLog: () => ({ timelineProps: {} }),
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/activities'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/activities')
    >),
  }),
)

const demand: ModuleDto = {
  name: 'demand-management',
  displayName: 'Demand Management',
  description: 'Intake requests and the desks that review them.',
  isEnabled: false,
  requiredModules: [],
  requiredPlatform: [],
  requiredBy: [],
}

vi.mock(
  import('@/src/store/features/admin/modules-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetModulesQuery: () => ({
        data: [demand],
        isLoading: false,
        refetch: mockRefetch,
      }),
      useSetModuleStateMutation: () => [
        (arg: unknown) => ({ unwrap: () => mockSetState(arg) }),
      ],
      useGetModuleActivitiesQuery: () => ({}),
      useLazyGetModuleActivitiesQuery: () => [vi.fn()],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/modules-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/modules-api')
    >),
  }),
)

describe('ModulesPage', () => {
  beforeEach(() => vi.clearAllMocks())

  it('turns a module on and says so', async () => {
    // Arrange
    mockSetState.mockResolvedValue(undefined)
    render(<ModulesPage />)

    // Act
    await userEvent.click(screen.getByRole('switch'))

    // Assert
    await waitFor(() =>
      expect(mockSuccess).toHaveBeenCalledWith('Demand Management turned on.'),
    )
    expect(mockSetState).toHaveBeenCalledWith({
      name: 'demand-management',
      isEnabled: true,
    })
    expect(mockRefetch).not.toHaveBeenCalled()
  })

  it('shows why a change was refused, and loads the modules as they now stand', async () => {
    // Arrange
    const reason = 'Demand Management requires Teams, which is off.'
    mockSetState.mockRejectedValue(refused({ status: 400, detail: reason }))
    render(<ModulesPage />)

    // Act
    await userEvent.click(screen.getByRole('switch'))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(reason))
    expect(mockRefetch).toHaveBeenCalledOnce()
  })
})
