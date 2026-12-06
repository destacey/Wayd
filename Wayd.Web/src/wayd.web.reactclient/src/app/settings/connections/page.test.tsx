import React from 'react'
import { act, render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import ConnectionsPage from './page'

const mockError = vi.fn()

// The page without its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authorizePage: (Component: React.ComponentType<any>) => Component,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/hoc'), unknown>
  > as unknown as Partial<typeof import('@/src/components/hoc')>),
}))

// No create permission, so the page offers no create form.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => false }),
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

// A grid that lists the rows' names, since jsdom gives the real one no height.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      WaydGrid: ({ data }: { data: { id: string; name: string }[] }) => (
        <ul>
          {data.map((row) => (
            <li key={row.id}>{row.name}</li>
          ))}
        </ul>
      ),
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/wayd-grid'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/wayd-grid')
    >),
  }),
)

let mockConnectionsQuery: { data?: unknown[]; error?: unknown } = {}
// The connections, so their load can succeed or fail.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetConnectionsQuery: () => ({
        isLoading: false,
        refetch: vi.fn(),
        ...mockConnectionsQuery,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/connections-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/connections-api')
    >),
  }),
)

const renderPage = async () =>
  await act(async () => render(<ConnectionsPage />))

describe('ConnectionsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockConnectionsQuery = {}
  })

  it('lists the connections', async () => {
    // Arrange
    mockConnectionsQuery = { data: [{ id: 'c-1', name: 'Acme Boards' }] }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Acme Boards')).toBeInTheDocument()
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load connections.',
    ],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
  ])('%s once when the list fails', async (_, error, toast) => {
    // Arrange
    mockConnectionsQuery = { error }

    // Act
    await renderPage()

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
  })
})
