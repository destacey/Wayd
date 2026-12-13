import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MethodologyMetricDefaultsDto } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import MethodologyMetricSetEditor, {
  MethodologyMetricSetEditorProps,
} from './methodology-metric-set-editor'

const mockSet = vi.fn()
const mockReset = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// Only the save and reset calls.
vi.mock(
  import('@/src/store/features/admin/system-settings-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useSetTeamMetricDefaultsMutation: () => [mockSet, { isLoading: false }],
      useResetTeamMetricDefaultsMutation: () => [
        mockReset,
        { isLoading: false },
      ],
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

// Only the toasts the editor shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ success: mockSuccess, error: mockError }),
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

const resolves = () => ({ unwrap: () => Promise.resolve(null) })
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const metric = (
  code: string,
  name: string,
  position: number | null,
  requiresCadence = false,
) => ({
  code,
  name,
  description: `${name} described.`,
  requiresCadence,
  position,
})

const kanban: MethodologyMetricDefaultsDto = {
  methodology: 'Kanban',
  isCustomized: false,
  metrics: [
    metric('work.team-cycle-time', 'Cycle Time', 3),
    metric('work.team-work-in-progress', 'Work in Progress', 1),
    metric('work.team-throughput', 'Throughput', 2),
    metric('work.team-velocity', 'Velocity', null, true),
    metric('work.team-aging', 'Aging', null),
  ],
}

const renderEditor = (
  overrides: Partial<MethodologyMetricSetEditorProps> = {},
) =>
  render(
    <MethodologyMetricSetEditor set={kanban} canUpdate={true} {...overrides} />,
  )

const namesIn = (label: string) =>
  within(screen.getByRole('list', { name: label }))
    .getAllByRole('listitem')
    .map((item) => within(item).getAllByText(/./)[0].textContent)

const inSet = () =>
  within(screen.getByRole('list', { name: 'Kanban default set' }))
    .getAllByRole('listitem')
    .map((item) => item.textContent ?? '')

describe('MethodologyMetricSetEditor', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockSet.mockReturnValue(resolves())
    mockReset.mockReturnValue(resolves())
  })

  it('lists the set in order and the rest by name', () => {
    // Act
    renderEditor()

    // Assert
    expect(inSet()).toEqual([
      expect.stringContaining('Work in Progress'),
      expect.stringContaining('Throughput'),
      expect.stringContaining('Cycle Time'),
    ])
    expect(namesIn('Not in the Kanban default set')).toEqual([
      'Aging',
      'Velocity',
    ])
  })

  it('marks a metric that needs a reporting cadence', () => {
    // Act
    renderEditor()

    // Assert
    expect(
      screen.getByText('Kanban teams with a reporting cadence'),
    ).toBeInTheDocument()
  })

  it('saves the set in its new order after a move', async () => {
    // Arrange
    renderEditor()

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Move Cycle Time up' }),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSet).toHaveBeenCalledWith({
      methodology: 'Kanban',
      request: {
        metrics: [
          'work.team-work-in-progress',
          'work.team-cycle-time',
          'work.team-throughput',
        ],
      },
    })
    expect(mockSuccess).toHaveBeenCalledWith('Kanban default metric set saved.')
  })

  it('moves a metric down', async () => {
    // Arrange
    renderEditor()

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Move Work in Progress down' }),
    )

    // Assert
    expect(inSet()[0]).toContain('Throughput')
    expect(inSet()[1]).toContain('Work in Progress')
  })

  it('saves an added metric last and a removed one left out', async () => {
    // Arrange
    renderEditor()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add Velocity' }))
    await userEvent.click(
      screen.getByRole('button', { name: 'Remove Throughput' }),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSet).toHaveBeenCalledWith({
      methodology: 'Kanban',
      request: {
        metrics: [
          'work.team-work-in-progress',
          'work.team-cycle-time',
          'work.team-velocity',
        ],
      },
    })
    expect(namesIn('Not in the Kanban default set')).toEqual([
      'Aging',
      'Throughput',
    ])
  })

  it('offers no save until the set changes, and none once it is put back', async () => {
    // Arrange
    renderEditor()
    const save = screen.getByRole('button', { name: 'Save' })
    expect(save).toBeDisabled()

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Move Throughput up' }),
    )
    expect(save).toBeEnabled()
    await userEvent.click(
      screen.getByRole('button', { name: 'Move Throughput down' }),
    )

    // Assert
    expect(save).toBeDisabled()
  })

  it('discards changes', async () => {
    // Arrange
    renderEditor()
    await userEvent.click(
      screen.getByRole('button', { name: 'Remove Throughput' }),
    )

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Discard changes' }),
    )

    // Assert
    expect(inSet()).toHaveLength(3)
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('keeps the last metric in the set', () => {
    // Arrange
    const single: MethodologyMetricDefaultsDto = {
      ...kanban,
      metrics: [metric('work.team-throughput', 'Throughput', 1)],
    }

    // Act
    renderEditor({ set: single })

    // Assert
    expect(
      screen.getByRole('button', { name: 'Remove Throughput' }),
    ).toBeDisabled()
  })

  it('disables moving the first up and the last down', () => {
    // Act
    renderEditor()

    // Assert
    expect(
      screen.getByRole('button', { name: 'Move Work in Progress up' }),
    ).toBeDisabled()
    expect(
      screen.getByRole('button', { name: 'Move Cycle Time down' }),
    ).toBeDisabled()
    expect(
      screen.getByRole('button', { name: 'Move Throughput up' }),
    ).toBeEnabled()
  })

  it('shows the server refusal when a save fails', async () => {
    // Arrange
    mockSet.mockReturnValue(
      rejects(
        refused({ status: 400, detail: 'Velocity does not apply to Kanban.' }),
      ),
    )
    renderEditor()
    await userEvent.click(screen.getByRole('button', { name: 'Add Aging' }))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockError).toHaveBeenCalledWith('Velocity does not apply to Kanban.')
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it('offers a return to the shipped set only once the set is chosen', async () => {
    // Arrange
    renderEditor({ set: { ...kanban, isCustomized: true } })

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: "Return to Wayd's default" }),
    )
    await userEvent.click(
      await screen.findByRole('button', { name: "Return to Wayd's" }),
    )

    // Assert
    expect(mockReset).toHaveBeenCalledWith('Kanban')
    expect(mockSuccess).toHaveBeenCalledWith(
      "Kanban default metric set returned to Wayd's.",
    )
  })

  it('offers no return to the shipped set while it is in effect', () => {
    // Act
    renderEditor()

    // Assert
    expect(
      screen.queryByRole('button', { name: "Return to Wayd's default" }),
    ).not.toBeInTheDocument()
  })

  it('takes a fresh copy of the set in place of unsaved edits', async () => {
    // Arrange
    const { rerender } = renderEditor()
    await userEvent.click(
      screen.getByRole('button', { name: 'Remove Throughput' }),
    )

    // Act
    rerender(
      <MethodologyMetricSetEditor
        set={{
          ...kanban,
          metrics: [
            metric('work.team-throughput', 'Throughput', 1),
            metric('work.team-work-in-progress', 'Work in Progress', null),
          ],
        }}
        canUpdate={true}
      />,
    )

    // Assert
    expect(inSet()).toEqual([expect.stringContaining('Throughput')])
  })

  it('offers no changes without permission to update', () => {
    // Act
    renderEditor({ canUpdate: false })

    // Assert
    expect(inSet()).toHaveLength(3)
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })
})
