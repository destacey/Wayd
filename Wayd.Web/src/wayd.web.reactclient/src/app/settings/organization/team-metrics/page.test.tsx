import React from 'react'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import TeamMetricsSettingsPage from './page'

const mockRefetch = vi.fn()
let mockSettings: {
  data?: object
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}

// Every permission held.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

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

// The activity card is not under test.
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

// The default sets load what the test sets; the activity queries answer nothing.
vi.mock(
  import('@/src/store/features/admin/system-settings-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetTeamMetricDefaultsQuery: () => ({
        ...mockSettings,
        refetch: mockRefetch,
      }),
      useGetTeamMetricDefaultsActivitiesQuery: () => ({}),
      useLazyGetTeamMetricDefaultsActivitiesQuery: () => [vi.fn()],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/system-settings-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/system-settings-api')
    >),
  }),
)

// The editor stands in for itself, so the test sees which sets were offered.
vi.mock(import('./_components/methodology-metric-set-editor'), () => ({
  default: ({ set }: { set: { methodology: string } }) => (
    <form aria-label={`${set.methodology} editor`} />
  ),
}))

const FAILED = 'Failed to load the default team metric sets.'

const loaded = {
  methodologies: [
    { methodology: 'Scrum', isCustomized: true, metrics: [] },
    { methodology: 'Kanban', isCustomized: false, metrics: [] },
  ],
}

describe('TeamMetricsSettingsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockSettings = { data: loaded, isLoading: false, isFetching: false }
  })

  it('offers an editor per methodology once the sets load', () => {
    // Arrange & Act
    render(<TeamMetricsSettingsPage />)

    // Assert
    expect(screen.getAllByRole('form').map((f) => f.ariaLabel)).toEqual([
      'Scrum editor',
      'Kanban editor',
    ])
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('says which sets the organization has chosen', () => {
    // Arrange & Act
    render(<TeamMetricsSettingsPage />)

    // Assert
    const card = (title: string) =>
      screen
        .getByText(title, { selector: '.ant-card-head-title' })
        .closest('.ant-card') as HTMLElement
    expect(within(card('Scrum')).getByText('Customized')).toBeInTheDocument()
    expect(
      within(card('Kanban')).queryByText('Customized'),
    ).not.toBeInTheDocument()
  })

  it('offers Retry, never an empty editor, when the load fails', async () => {
    // Arrange
    mockSettings = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    render(<TeamMetricsSettingsPage />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the editors when a refresh fails', () => {
    // Arrange — a reload after a save, failing with the sets still held
    mockSettings = {
      data: loaded,
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }

    // Act
    render(<TeamMetricsSettingsPage />)

    // Assert
    expect(screen.getAllByRole('form')).toHaveLength(2)
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })
})
