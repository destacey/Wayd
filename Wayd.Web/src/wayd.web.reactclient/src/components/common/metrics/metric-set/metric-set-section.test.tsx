import type { Mock } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  useGetMetricSetQuery,
  useGetMetricValuesQuery,
} from '@/src/store/features/common/metrics-api'
import MetricSetSection from './metric-set-section'
import { cycleTime, metricSet, setMetric } from './test-data'

vi.mock('@/src/store/features/common/metrics-api', () => ({
  useGetMetricSetQuery: vi.fn(),
  useGetMetricValuesQuery: vi.fn(),
  useSaveMetricSetMutation: () => [vi.fn(), { isLoading: false }],
  useResetMetricSetMutation: () => [vi.fn(), { isLoading: false }],
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))

const mockSet = useGetMetricSetQuery as unknown as Mock
const mockValues = useGetMetricValuesQuery as unknown as Mock

const subject = {
  subjectType: 'organization.team',
  subjectId: 'team-1',
} as const

const values = [
  {
    code: 'work.team-velocity',
    value: 21,
    sizingMethod: 'StoryPoints',
    sampleSize: 6,
  },
  {
    code: 'work.team-cycle-time',
    value: null,
    noValueReason: 'No items were finished in the last 90 days.',
  },
]

describe('MetricSetSection', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockSet.mockReturnValue({ data: metricSet(), isLoading: false })
    mockValues.mockReturnValue({ data: values, isFetching: false })
  })

  it('shows each metric in order, with its value and its window', () => {
    // Act
    render(<MetricSetSection subject={subject} />)

    // Assert
    const titles = screen
      .getAllByText(/^(Velocity|Cycle Time)$/)
      .map((e) => e.textContent)
    expect(titles).toEqual(['Velocity', 'Cycle Time'])
    expect(screen.getByText('21')).toBeInTheDocument()
    expect(screen.getByText('story points')).toBeInTheDocument()
    expect(screen.getByText('Last 6 sprints')).toBeInTheDocument()
  })

  it('shows a dash and the reason for a metric with no value', () => {
    // Act
    render(<MetricSetSection subject={subject} />)

    // Assert
    expect(screen.getByText('—')).toBeInTheDocument()
    expect(
      screen.getByText('No items were finished in the last 90 days.'),
    ).toBeInTheDocument()
  })

  it('marks a saved metric that no longer applies', () => {
    // Arrange
    mockSet.mockReturnValue({
      data: metricSet({
        isDefault: false,
        metrics: [setMetric({ applies: false }), cycleTime()],
      }),
      isLoading: false,
    })

    // Act
    render(<MetricSetSection subject={subject} />)

    // Assert
    expect(screen.getByText('No longer applies')).toBeInTheDocument()
  })

  it('draws the cards while the values are computed', () => {
    // Arrange
    mockValues.mockReturnValue({ data: undefined, isFetching: true })

    // Act
    const { container } = render(<MetricSetSection subject={subject} />)

    // Assert
    expect(container.querySelectorAll('.ant-skeleton')).toHaveLength(2)
    expect(screen.queryByText('21')).toBeNull()
  })

  it('draws a just-added metric as on its way while the values reload, not as without a value', () => {
    // Arrange — the old values cover velocity only
    mockValues.mockReturnValue({ data: [values[0]], isFetching: true })

    // Act
    const { container } = render(<MetricSetSection subject={subject} />)

    // Assert
    expect(container.querySelectorAll('.ant-skeleton')).toHaveLength(1)
    expect(screen.getByText('21')).toBeInTheDocument()
    expect(screen.queryByText('—')).toBeNull()
  })

  it('names a card that opens a report with what it shows', () => {
    // Act
    render(
      <MetricSetSection
        subject={subject}
        onOpenMetric={(m) =>
          m.code === 'work.team-velocity' ? () => undefined : undefined
        }
      />,
    )

    // Assert
    expect(
      screen.getByRole('button', {
        name: 'Velocity: 21 story points, last 6 sprints. Open its report.',
      }),
    ).toBeInTheDocument()
  })

  it('opens the configuring drawer when asked, for whoever may change the metrics', async () => {
    // Act
    render(<MetricSetSection subject={subject} configuring />)

    // Assert
    expect(await screen.findByText('Configure metrics')).toBeInTheDocument()
  })

  it('opens no configuring drawer for whoever may not change the metrics', () => {
    // Arrange
    mockSet.mockReturnValue({
      data: metricSet({ canManage: false }),
      isLoading: false,
    })

    // Act
    render(<MetricSetSection subject={subject} configuring />)

    // Assert
    expect(screen.queryByText('Configure metrics')).toBeNull()
  })

  it('shows a failed load with a retry, not an empty section', () => {
    // Arrange
    mockSet.mockReturnValue({
      data: undefined,
      error: { status: 500 },
      isLoading: false,
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    render(<MetricSetSection subject={subject} />)

    // Assert
    expect(screen.getByText('Failed to load the metrics.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })

  it('leads a card to the report behind it', async () => {
    // Arrange
    const open = vi.fn()
    render(
      <MetricSetSection
        subject={subject}
        onOpenMetric={(m) =>
          m.code === 'work.team-velocity' ? open : undefined
        }
      />,
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: /^Velocity:/ }))

    // Assert
    expect(open).toHaveBeenCalled()
    expect(screen.queryByRole('button', { name: 'Cycle Time' })).toBeNull()
  })
})
