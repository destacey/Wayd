import { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { StatusWorkflowDetailsDto } from '@/src/services/api/wayd.schemas'
import StatusWorkflowDetailsPage from './page'

// notFound, so a test can see it was called; the section comes from the URL.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
    useSearchParams: () => new URLSearchParams(),
  } satisfies Partial<
    Record<keyof typeof import('next/navigation'), unknown>
  > as unknown as Partial<typeof import('next/navigation')>),
}))

// The page without its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    authorizePage: (Component: unknown) => Component,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/hoc'), unknown>
  > as unknown as Partial<typeof import('@/src/components/hoc')>),
}))

// Only the permission checks the page makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The activity log's state, which these tests never open.
vi.mock(
  import('@/src/components/common/activities'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useActivityLog: () => ({ timelineProps: {}, exportProps: {} }),
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/activities'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/activities')
    >),
  }),
)

// The record's frame, reduced to its name, so a test can see the record kept.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    RecordLayout: ({ record }: { record: { name: string } }) => (
      <h1>{record.name}</h1>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/record'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/record')>),
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the status workflow</div>,
}))

const mockRefetch = vi.fn()
let mockWorkflowQuery: {
  data?: StatusWorkflowDetailsDto
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

// The workflow's load, whose state each test chooses.
vi.mock(
  import('@/src/store/features/common/status-workflows-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetStatusWorkflowQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockWorkflowQuery,
        refetch: mockRefetch,
      }),
      useGetStatusWorkflowActivitiesQuery: () => ({}),
      useLazyGetStatusWorkflowActivitiesQuery: () => [vi.fn()],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/status-workflows-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/status-workflows-api')
    >),
  }),
)

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={null}>
        <StatusWorkflowDetailsPage params={Promise.resolve({ key: '7' })} />
      </Suspense>,
    ),
  )

describe('StatusWorkflowDetailsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockWorkflowQuery = {}
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockWorkflowQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers Retry when the workflow fails to load: %s', async (_, error) => {
    // Arrange
    mockWorkflowQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(
      screen.getByText('Failed to load the status workflow'),
    ).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).toBeNull()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it.each([
    ['the first load', { isLoading: true, isFetching: true }],
    ['a retry', { error: refused({ status: 500 }), isFetching: true }],
  ])('shows the skeleton during %s', async (_, query) => {
    // Arrange
    mockWorkflowQuery = query

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the status workflow')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('keeps the workflow, under a banner, when a refetch fails', async () => {
    // Arrange — a reload after a change, failing with the workflow still held
    mockWorkflowQuery = {
      data: {
        id: 'sw-7',
        key: 7,
        name: 'Product Lifecycle',
      } satisfies Partial<StatusWorkflowDetailsDto> as StatusWorkflowDetailsDto,
      error: refused({ status: 500 }),
    }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Product Lifecycle')).toBeInTheDocument()
    expect(
      screen.getByText(
        'The status workflow could not be refreshed, so what is shown may be out of date.',
      ),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('Failed to load the status workflow'),
    ).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })
})
