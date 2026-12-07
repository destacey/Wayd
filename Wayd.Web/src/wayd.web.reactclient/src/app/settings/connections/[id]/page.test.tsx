import React, { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import ConnectionDetailsPage from './page'

// The page's navigation: not-found is a spy, so a 404 can be seen.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
    usePathname: () => '/settings/connections/c-3',
    useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
    useSearchParams: () => new URLSearchParams(),
  } satisfies Partial<
    Record<keyof typeof import('next/navigation'), unknown>
  > as unknown as Partial<typeof import('next/navigation')>),
}))

// The page without its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authorizePage: (Component: React.ComponentType<any>) => Component,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/hoc'), unknown>
  > as unknown as Partial<typeof import('@/src/components/hoc')>),
}))

// Every claim granted, so every action is offered.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The page's actions as plain buttons.
vi.mock(import('@/src/components/common'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    PageActions: ({
      actionItems,
    }: {
      actionItems: { key: string; label?: string; onClick?: () => void }[]
    }) => (
      <div>
        {actionItems
          .filter((item) => item.label)
          .map((item) => (
            <button key={item.key} type="button" onClick={item.onClick}>
              {item.label}
            </button>
          ))}
      </div>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common')>),
}))

// The record shell, rendering its name, actions and overview.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    RecordLayout: ({
      record,
      children,
    }: {
      record: { name: string; actions?: React.ReactNode }
      children: (section: string) => React.ReactNode
    }) => (
      <div>
        <div>{record.name}</div>
        {record.actions}
        {children('overview')}
      </div>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/record'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/record')>),
}))

// The activity log, which the overview never shows.
vi.mock(
  import('@/src/components/common/activities'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useActivityLog: () => ({ timelineProps: {} }),
      ActivityLogTimeline: () => null,
      ActivityLogExportButton: () => null,
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/activities'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/activities')
    >),
  }),
)

// Every connector's details as one placeholder.
vi.mock(import('./_components/detail-registry'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    getDetailEntry: () => ({ Details: () => <div>Connection details</div> }),
  } satisfies Partial<
    Record<keyof typeof import('./_components/detail-registry'), unknown>
  > as unknown as Partial<typeof import('./_components/detail-registry')>),
}))

// The activate dialog, tested on its own; here only whether it is open.
vi.mock(
  import('../_components/connection-active-form'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      default: ({ isActive }: { isActive: boolean }) => (
        <div role="dialog">
          {isActive ? 'Confirm deactivate' : 'Confirm activate'}
        </div>
      ),
    } satisfies Partial<
      Record<
        keyof typeof import('../_components/connection-active-form'),
        unknown
      >
    > as unknown as Partial<
      typeof import('../_components/connection-active-form')
    >),
  }),
)

// The skeleton, as text.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the connection</div>,
}))

let mockConnectionQuery: {
  data?: unknown
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
} = {}
const mockRefetch = vi.fn()
// The connection, so its load can succeed or fail.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetConnectionQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockConnectionQuery,
        refetch: mockRefetch,
      }),
      useGetConnectionActivitiesQuery: () => ({}),
      useLazyGetConnectionActivitiesQuery: () => [vi.fn()],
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

const connection = {
  id: 'c-3',
  name: 'Acme Boards',
  isActive: true,
  connector: { id: 0, name: 'Azure DevOps' },
}

const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Loading page</div>}>
        <ConnectionDetailsPage params={Promise.resolve({ id: 'c-3' })} />
      </Suspense>,
    ),
  )

describe('ConnectionDetailsPage', () => {
  beforeEach(() => {
    mockConnectionQuery = { data: connection }
    vi.mocked(notFound).mockClear()
    mockRefetch.mockClear()
  })

  it('shows the connection', async () => {
    // Arrange
    mockConnectionQuery = { data: connection }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Acme Boards')).toBeInTheDocument()
    expect(screen.getByText('Connection details')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry for %s, without the server text', async (_, error) => {
    // Arrange
    mockConnectionQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the connection'),
    ).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockConnectionQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('shows the skeleton while loading', async () => {
    // Arrange
    mockConnectionQuery = { isLoading: true, isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the connection')).toBeInTheDocument()
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows the skeleton, not the error, while a retry runs', async () => {
    // Arrange
    mockConnectionQuery = { error: refused({ status: 500 }), isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the connection')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('keeps the page after a failed refetch, offering Retry and no Edit', async () => {
    // Arrange
    mockConnectionQuery = { data: connection, error: refused({ status: 500 }) }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(mockRefetch).toHaveBeenCalled()
    expect(screen.getAllByText('Acme Boards').length).toBeGreaterThan(0)
    expect(
      screen.getByText(
        'The connection could not be refreshed, so what is shown may be out of date.',
      ),
    ).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit' })).toBeNull()
    expect(
      screen.getByRole('button', { name: 'Deactivate' }),
    ).toBeInTheDocument()
  })

  it('keeps an open dialog when the refetch after a change fails', async () => {
    // Arrange
    mockConnectionQuery = { data: connection }
    const params = Promise.resolve({ id: 'c-3' })
    const page = () => (
      <Suspense fallback={<div>Loading page</div>}>
        <ConnectionDetailsPage params={params} />
      </Suspense>
    )
    const view = await act(async () => render(page()))
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate' }))

    // Act
    mockConnectionQuery = { data: connection, error: refused({ status: 500 }) }
    await act(async () => view.rerender(page()))

    // Assert
    expect(screen.getByRole('dialog')).toHaveTextContent('Confirm deactivate')
  })

  it('confirms before deactivating the connection', async () => {
    // Arrange
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate' }))

    // Assert
    expect(screen.getByRole('dialog')).toHaveTextContent('Confirm deactivate')
  })
})
