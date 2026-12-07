import React from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import KpiMetricsSettingsPage from './page'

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

// The page itself, not its permission and feature flag wrappers.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: React.ComponentType<any>) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
  requireFeatureFlag: ((Component: React.ComponentType<any>) =>
    Component) as unknown as typeof import('@/src/components/hoc').requireFeatureFlag,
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

// The settings load the test sets; the activity queries answer nothing.
vi.mock(
  import('@/src/store/features/admin/system-settings-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetKpiMetricsSettingsQuery: () => ({
        ...mockSettings,
        refetch: mockRefetch,
      }),
      useGetKpiMetricsSettingsActivitiesQuery: () => ({}),
      useLazyGetKpiMetricsSettingsActivitiesQuery: () => [vi.fn()],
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

// The form stands in for itself, so the test sees whether it was offered.
vi.mock(import('./_components/kpi-metrics-settings-form'), () => ({
  default: () => <form aria-label="settings form" />,
}))

const FAILED = 'Failed to load the KPI metrics settings.'

describe('KpiMetricsSettingsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockSettings = { data: {}, isLoading: false, isFetching: false }
  })

  it('offers the form once the settings load', () => {
    // Arrange / Act
    render(<KpiMetricsSettingsPage />)

    // Assert
    expect(
      screen.getByRole('form', { name: 'settings form' }),
    ).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('offers Retry, never an empty form, when the load fails', async () => {
    // Arrange
    mockSettings = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    render(<KpiMetricsSettingsPage />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(
      screen.queryByRole('form', { name: 'settings form' }),
    ).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange — how RTK reports a refetch after a failure
    mockSettings = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    render(<KpiMetricsSettingsPage />)

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('keeps the form when a refresh fails', () => {
    // Arrange — a reload after a save, failing with the settings still held
    mockSettings = {
      data: {},
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }

    // Act
    render(<KpiMetricsSettingsPage />)

    // Assert
    expect(
      screen.getByRole('form', { name: 'settings form' }),
    ).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })
})
