import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import {
  SprintDetailsDto,
  SprintType,
  SprintTypeSource,
} from '@/src/services/api/wayd.schemas'
import ChangeSprintLifecycleForm, {
  SprintLifecycleAction,
} from './change-sprint-lifecycle-form'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { toInstant, type Instant, instantTime } from '@/src/utils/instant'

const startSprint = vi.fn()
const completeSprint = vi.fn()
const reopenSprint = vi.fn()
const errorMessage = vi.fn()
const successMessage = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: errorMessage,
    success: successMessage,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/work-management/sprints-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useStartSprintMutation: (() => [
      startSprint,
    ]) as unknown as typeof import('@/src/store/features/work-management/sprints-api').useStartSprintMutation,
    useCompleteSprintMutation: (() => [
      completeSprint,
    ]) as unknown as typeof import('@/src/store/features/work-management/sprints-api').useCompleteSprintMutation,
    useReopenSprintMutation: (() => [
      reopenSprint,
    ]) as unknown as typeof import('@/src/store/features/work-management/sprints-api').useReopenSprintMutation,
  }),
)

const problem = (
  status: number,
  detail?: string,
  errors?: Record<string, string[]>,
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/sprints/sprint-2/start',
  headers: {},
  detail,
  errors,
})

/** A window from `fromHours` to `toHours` relative to now. */
function window(fromHours: number, toHours?: number) {
  const now = Date.now()
  return {
    earliest: toInstant(new Date(now + fromHours * 3_600_000)),
    latest:
      toHours === undefined
        ? undefined
        : toInstant(new Date(now + toHours * 3_600_000)),
  }
}

const sprint: SprintDetailsDto = {
  id: 'sprint-2',
  key: 202,
  name: '26.3.3',
  state: { id: 1, name: 'Future' },
  start: asCalendarDate('2026-08-31'),
  end: asCalendarDate('2026-09-13'),
  team: { id: 't1', key: 14, name: 'Team Atlas', code: 'AT', type: 'Team' },
  overlapsPreviousSprint: false,
  overlapsNextSprint: false,
  teamDaysOff: [],
  workingDayHours: 8,
  teamIsActive: true,
  holidays: [],
  workingDays: [],
  canManageSprint: true,
  canStart: true,
  canComplete: false,
  canReopen: false,
  sprintType: SprintType.Standard,
  sprintTypeSource: SprintTypeSource.Default,
  startWindow: window(-48),
}

const openSprint = { id: 'sprint-1', key: 201, name: '26.3.2' }

const renderForm = (
  action: SprintLifecycleAction,
  overrides: Partial<SprintDetailsDto> = {},
  onFormComplete = vi.fn(),
) =>
  render(
    <ChangeSprintLifecycleForm
      sprint={{ ...sprint, ...overrides }}
      action={action}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

describe('ChangeSprintLifecycleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    startSprint.mockResolvedValue({ data: undefined })
    completeSprint.mockResolvedValue({ data: undefined })
    reopenSprint.mockResolvedValue({ data: undefined })
  })

  it('starts without completing another sprint when none is open', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    renderForm(SprintLifecycleAction.Start, {}, onFormComplete)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Start Sprint' }))

    // Assert
    expect(startSprint).toHaveBeenCalledWith({
      id: 'sprint-2',
      key: 202,
      completeOpenSprintId: undefined,
      startedAt: expect.any(Date),
      openSprint: undefined,
    })
    expect(onFormComplete).toHaveBeenCalled()
    expect(screen.queryByText(/also completes/)).not.toBeInTheDocument()
  })

  it('names the open sprint and confirms completing it', async () => {
    // Arrange — confirming this dialog is the confirmation the API asks for.
    renderForm(SprintLifecycleAction.Start, { openSprint })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Start Sprint' }))

    // Assert
    expect(
      screen.getByText(
        'Starting this sprint also completes "26.3.2" at the same moment.',
      ),
    ).toBeInTheDocument()
    expect(startSprint).toHaveBeenCalledWith({
      id: 'sprint-2',
      key: 202,
      completeOpenSprintId: 'sprint-1',
      startedAt: expect.any(Date),
      openSprint,
    })
  })

  it('completes the sprint', async () => {
    // Arrange
    renderForm(SprintLifecycleAction.Complete, {
      canComplete: true,
      completeWindow: window(-24),
    })

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Complete Sprint' }),
    )

    // Assert
    expect(completeSprint).toHaveBeenCalledWith({
      id: 'sprint-2',
      key: 202,
      completedAt: expect.any(Date),
    })
    expect(successMessage).toHaveBeenCalledWith(
      'Successfully completed sprint.',
    )
  })

  it('does not mention the open sprint when completing', () => {
    // Arrange / Act — only starting closes the other open sprint.
    renderForm(SprintLifecycleAction.Complete, { openSprint })

    // Assert
    expect(screen.queryByText(/also completes/)).not.toBeInTheDocument()
  })

  it('reopens the sprint', async () => {
    // Arrange
    renderForm(SprintLifecycleAction.Reopen, { canReopen: true })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Reopen Sprint' }))

    // Assert
    expect(reopenSprint).toHaveBeenCalledWith({ id: 'sprint-2', key: 202 })
  })

  it.each([
    [
      'a 400 shows its detail',
      problem(400, 'The sprint has not started.'),
      'The sprint has not started.',
    ],
    [
      'a 409 shows its detail',
      problem(409, 'The sprint was completed by someone else.'),
      'The sprint was completed by someone else.',
    ],
    [
      "a 500 shows the form's message",
      problem(500, 'NullReferenceException'),
      'An unexpected error occurred while completing the sprint.',
    ],
    [
      "a 422 naming no moment shows the form's message",
      problem(422, 'One or more validation errors occurred.', {
        Id: ['Id is required.'],
      }),
      'An unexpected error occurred while completing the sprint.',
    ],
  ])('stays open when the change fails: %s', async (_, error, shown) => {
    // Arrange
    const onFormComplete = vi.fn()
    completeSprint.mockResolvedValue({ error })
    renderForm(
      SprintLifecycleAction.Complete,
      { completeWindow: window(-24) },
      onFormComplete,
    )

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Complete Sprint' })),
    )

    // Assert
    expect(errorMessage).toHaveBeenCalledWith(shown)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('defaults to the latest moment when the window closed before now', async () => {
    // Arrange — the planned end has passed, so only an earlier start can be recorded.
    const closed = window(-72, -24) as { earliest: Instant; latest: Instant }
    renderForm(SprintLifecycleAction.Start, { startWindow: closed })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Start Sprint' }))

    // Assert
    const { startedAt } = startSprint.mock.calls[0][0] as { startedAt: Date }
    expect(startedAt.getTime()).toBeLessThanOrEqual(instantTime(closed.latest))
    expect(startedAt.getTime()).toBeGreaterThan(
      instantTime(closed.latest) - 60_000,
    )
  })

  it('notes when completing a sprint the team did not start', () => {
    // Arrange / Act
    renderForm(SprintLifecycleAction.Complete, {
      canComplete: true,
      completeWindow: window(-24),
    })

    // Assert
    expect(screen.getByText("This sprint wasn't started.")).toBeInTheDocument()
    expect(screen.getByText(/use Correct Actual Dates/)).toBeInTheDocument()
  })

  it('says nothing about the start when completing a started sprint', () => {
    // Arrange / Act
    renderForm(SprintLifecycleAction.Complete, {
      canComplete: true,
      completeWindow: window(-24),
      started: toInstant(new Date(Date.now() - 48 * 3_600_000)),
    })

    // Assert
    expect(
      screen.queryByText("This sprint wasn't started."),
    ).not.toBeInTheDocument()
  })

  it('offers no moment when reopening', () => {
    // Arrange / Act
    renderForm(SprintLifecycleAction.Reopen, { canReopen: true })

    // Assert
    expect(screen.queryByLabelText('Started')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Completed')).not.toBeInTheDocument()
  })

  it("marks the moment when the API's validation names it", async () => {
    // Arrange
    startSprint.mockResolvedValue({
      error: problem(422, 'One or more validation errors occurred.', {
        StartedAt: ['Started must be within the start window.'],
      }),
    })
    renderForm(SprintLifecycleAction.Start)

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Start Sprint' })),
    )

    // Assert
    expect(errorMessage).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(
      await screen.findByText('Started must be within the start window.'),
    ).toBeInTheDocument()
  })
})
