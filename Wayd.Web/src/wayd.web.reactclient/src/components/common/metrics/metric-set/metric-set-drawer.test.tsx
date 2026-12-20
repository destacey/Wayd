import { act, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import MetricSetDrawer, { MetricSetDrawerProps } from './metric-set-drawer'
import { cycleTime, metricSet, setMetric } from './test-data'

const mockSave = vi.fn()
const mockReset = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

vi.mock(
  import('@/src/store/features/common/metrics-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useSaveMetricSetMutation: (() => [mockSave, { isLoading: false }]) as never,
    useResetMetricSetMutation: (() => [
      mockReset,
      { isLoading: false },
    ]) as never,
  }),
)

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMessage: (() => ({ success: mockSuccess, error: mockError })) as never,
  }),
)

// jsdom has no layout, so no sensor can drive a drag. The real DndContext
// renders; its handlers are captured so a test can fire the drop.
const mockDndRendered = vi.fn()
vi.mock(import('@dnd-kit/core'), async (importOriginal) => {
  const actual = await importOriginal()
  const CapturingDndContext = (props: any) => {
    mockDndRendered(props)
    return <actual.DndContext {...props} />
  }
  return {
    ...actual,
    DndContext: CapturingDndContext as unknown as typeof actual.DndContext,
  }
})

const drop = async (activeCode: string, overCode: string) => {
  await act(async () => {
    mockDndRendered.mock.lastCall![0].onDragEnd({
      active: { id: activeCode },
      over: { id: overCode },
    })
  })
}

const subject = {
  subjectType: 'organization.team',
  subjectId: 'team-1',
} as const
const resolves = () => ({ unwrap: () => Promise.resolve(null) })
const onClose = vi.fn()

const renderDrawer = (overrides: Partial<MetricSetDrawerProps> = {}) =>
  render(
    <MetricSetDrawer
      subject={subject}
      set={metricSet()}
      periodNounFor={() => 'sprints'}
      onClose={onClose}
      {...overrides}
    />,
  )

const saved = () => mockSave.mock.calls[0][0].request.metrics

describe('MetricSetDrawer', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockSave.mockReturnValue(resolves())
    mockReset.mockReturnValue(resolves())
  })

  it('saves nothing until something changes, for a set of its own', () => {
    // Act
    renderDrawer({ set: metricSet({ isDefault: false }) })

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('lets a record on the default keep the default set as its own', async () => {
    // Arrange
    renderDrawer()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSave).toHaveBeenCalledTimes(1)
  })

  it('follows the default again when the default window is typed in', async () => {
    // Arrange
    renderDrawer()
    const window = screen.getByRole('spinbutton', { name: 'Cycle Time window' })

    // Act
    await userEvent.type(window, '30')
    await userEvent.clear(window)
    await userEvent.type(window, '90')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(saved()[1].window).toBeNull()
  })

  it('saves the reordered set, leaving each default out', async () => {
    // Arrange
    renderDrawer()

    // Act
    await drop('work.team-cycle-time', 'work.team-velocity')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSave).toHaveBeenCalledWith({
      ...subject,
      request: {
        metrics: [
          {
            code: 'work.team-cycle-time',
            showOnHome: true,
            window: null,
            sampling: null,
          },
          {
            code: 'work.team-velocity',
            showOnHome: true,
            window: null,
            sampling: null,
          },
        ],
      },
    })
    expect(mockSuccess).toHaveBeenCalledWith("Platform Core's metrics saved.")
    expect(onClose).toHaveBeenCalled()
  })

  it('adds a metric that applies, and removes one', async () => {
    // Arrange
    renderDrawer()

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Add Throughput' }),
    )
    await userEvent.click(
      screen.getByRole('button', { name: 'Remove Velocity' }),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(saved().map((m: { code: string }) => m.code)).toEqual([
      'work.team-cycle-time',
      'work.team-throughput',
    ])
  })

  it('saves a window, a sampling and whether the home page shows the metric', async () => {
    // Arrange
    renderDrawer()

    // Act
    const window = screen.getByRole('spinbutton', { name: 'Cycle Time window' })
    await userEvent.type(window, '30')
    await userEvent.click(
      screen.getByRole('switch', { name: 'Show Velocity on the home page' }),
    )
    const percentile = screen.getByRole('spinbutton', {
      name: 'Cycle Time percentile of items kept',
    })
    await userEvent.clear(percentile)
    await userEvent.type(percentile, '85')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(saved()).toEqual([
      {
        code: 'work.team-velocity',
        showOnHome: false,
        window: null,
        sampling: null,
      },
      {
        code: 'work.team-cycle-time',
        showOnHome: true,
        window: { length: 30, unit: 'Days' },
        sampling: {
          statistic: 'Average',
          percentile: 85,
          outlierMethod: 'Balanced',
        },
      },
    ])
  })

  it('keeps a saved metric that no longer applies, marked as such', () => {
    // Act
    renderDrawer({
      set: metricSet({
        isDefault: false,
        metrics: [setMetric({ applies: false }), cycleTime()],
      }),
    })

    // Assert
    const chosen = screen.getByRole('list', { name: 'Chosen metrics' })
    expect(within(chosen).getByText('No longer applies')).toBeInTheDocument()
  })

  it('offers a way back to the default only to a record that saved its own set', async () => {
    // Arrange
    const { rerender } = renderDrawer()
    expect(
      screen.queryByRole('button', { name: 'Return to default' }),
    ).toBeNull()

    // Act
    rerender(
      <MetricSetDrawer
        subject={subject}
        set={metricSet({ isDefault: false })}
        periodNounFor={() => 'sprints'}
        onClose={onClose}
      />,
    )
    await userEvent.click(
      screen.getByRole('button', { name: 'Return to default' }),
    )
    await userEvent.click(
      within(await screen.findByRole('tooltip')).getByRole('button', {
        name: 'Return to default',
      }),
    )

    // Assert
    expect(mockReset).toHaveBeenCalledWith(subject)
    expect(onClose).toHaveBeenCalled()
  })

  it("shows the server's reason when the save collides with another", async () => {
    // Arrange
    mockSave.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 409,
            detail: 'Someone else changed these metrics. Reload and try again.',
          }),
        ),
    })
    renderDrawer()

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Show Velocity on the home page' }),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockError).toHaveBeenCalledWith(
      'Someone else changed these metrics. Reload and try again.',
    )
    expect(onClose).not.toHaveBeenCalled()
  })
})
