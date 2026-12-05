import { act, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import {
  SprintDetailsDto,
  SprintListDto,
  SprintType,
  SprintTypeSource,
} from '@/src/services/api/wayd.schemas'
import CorrectSprintActualDatesForm from './correct-sprint-actual-dates-form'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { asInstant, toInstant } from '@/src/utils/instant'

const correctActualDates = vi.fn()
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
    useCorrectSprintActualDatesMutation: (() => [
      correctActualDates,
    ]) as unknown as typeof import('@/src/store/features/work-management/sprints-api').useCorrectSprintActualDatesMutation,
  }),
)

const problem = (
  status: number,
  detail?: string,
  errors?: Record<string, string[]>,
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/sprints/actual-dates',
  headers: {},
  detail,
  errors,
})

const team = {
  id: 't1',
  key: 14,
  name: 'Team Atlas',
  code: 'CS',
  type: 'Team',
}

const sprintStarted = asInstant('2026-08-31T14:00:00Z')
const sprintCompleted = asInstant('2026-09-11T20:00:00Z')

const sprint: SprintDetailsDto = {
  id: 'sprint-2',
  key: 202,
  name: '26.3.3',
  state: { id: 1, name: 'Completed' },
  start: asCalendarDate('2026-08-31'),
  end: asCalendarDate('2026-09-13'),
  team,
  started: sprintStarted,
  completed: sprintCompleted,
  overlapsPreviousSprint: false,
  overlapsNextSprint: false,
  teamDaysOff: [],
  workingDayHours: 8,
  teamIsActive: true,
  holidays: [],
  workingDays: [],
  canManageSprint: true,
  canStart: false,
  canComplete: false,
  canReopen: false,
  sprintType: SprintType.Standard,
  sprintTypeSource: SprintTypeSource.Default,
}

const nextSprint: SprintListDto = {
  id: 'sprint-3',
  key: 203,
  name: '26.3.4',
  state: { id: 1, name: 'Completed' },
  start: asCalendarDate('2026-09-14'),
  end: asCalendarDate('2026-09-27'),
  team,
  started: asInstant('2026-09-11T20:00:00Z'),
  completed: asInstant('2026-09-25T20:00:00Z'),
  sprintType: SprintType.Standard,
  sprintTypeSource: SprintTypeSource.Default,
}

const renderForm = (
  overrides: Partial<SprintDetailsDto> = {},
  onFormComplete = vi.fn(),
) =>
  render(
    <CorrectSprintActualDatesForm
      sprint={{ ...sprint, ...overrides }}
      nextSprint={nextSprint}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

const saveButton = () => screen.getByRole('button', { name: 'Save' })

/**
 * Clears a picker through its clear icon, as a user does. The icon takes
 * pointer events only while the picker is hovered, which jsdom's styles never
 * reflect, so the check is skipped.
 */
const clearPicker = async (label: string) => {
  const picker = screen.getByLabelText(label).closest('.ant-picker')
  const clear = picker?.querySelector('.ant-picker-clear')
  if (!clear) throw new Error(`No clear icon for ${label}`)
  await userEvent.setup({ pointerEventsCheck: 0 }).click(clear)
}

describe('CorrectSprintActualDatesForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    correctActualDates.mockResolvedValue({ data: undefined })
  })

  it('offers no save until a date changes', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(saveButton()).toBeDisabled()
  })

  it('names the neighbouring sprint it can correct together', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByText('203 - 26.3.4')).toBeInTheDocument()
    expect(screen.getByLabelText('26.3.4 started')).toBeInTheDocument()
  })

  it('sends only the sprints that changed, a cleared value following the planned date', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    renderForm({}, onFormComplete)

    // Act
    await clearPicker('Completed')
    await userEvent.click(saveButton())

    // Assert
    expect(correctActualDates).toHaveBeenCalledWith({
      sprints: [
        {
          id: 'sprint-2',
          key: 202,
          started: new Date(sprintStarted),
          completed: undefined,
        },
      ],
    })
    expect(successMessage).toHaveBeenCalledWith(
      'Successfully corrected the actual dates.',
    )
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('sends a changed neighbour alongside the sprint', async () => {
    // Arrange
    renderForm()

    // Act
    await clearPicker('Completed')
    await clearPicker('26.3.4 started')
    await userEvent.click(saveButton())

    // Assert
    const { sprints } = correctActualDates.mock.calls[0][0] as {
      sprints: { id: string }[]
    }
    expect(sprints.map((s) => s.id)).toEqual(['sprint-2', 'sprint-3'])
  })

  it('refuses a completion that is not after the start', () => {
    // Arrange / Act
    renderForm({ completed: asInstant('2026-08-31T13:00:00Z') })

    // Assert
    expect(screen.getByText('Must be after the start.')).toBeInTheDocument()
    expect(saveButton()).toBeDisabled()
  })

  it('refuses a moment in the future', () => {
    // Arrange / Act
    renderForm({
      started: toInstant(new Date(Date.now() - 3_600_000)),
      completed: toInstant(new Date(Date.now() + 3_600_000)),
    })

    // Assert
    expect(screen.getByText("Can't be in the future.")).toBeInTheDocument()
    expect(saveButton()).toBeDisabled()
  })

  it('shows an unrecorded date as not recorded', async () => {
    // Arrange
    renderForm()

    // Act
    await clearPicker('Completed')

    // Assert
    expect(screen.getByLabelText('Completed')).toHaveAttribute(
      'placeholder',
      'Not recorded',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      problem(
        400,
        "26.3.3 can't be completed after 26.3.4 starts. Correct both together.",
      ),
      "26.3.3 can't be completed after 26.3.4 starts. Correct both together.",
    ],
    [
      "a 500 shows the form's message",
      problem(500, 'NullReferenceException'),
      'An unexpected error occurred while correcting the actual dates.',
    ],
    [
      "a 422 naming no date shows the form's message",
      problem(422, 'One or more validation errors occurred.', {
        Sprints: ['Sprints must not be empty.'],
      }),
      'An unexpected error occurred while correcting the actual dates.',
    ],
  ])('stays open when the correction fails: %s', async (_, error, shown) => {
    // Arrange
    const onFormComplete = vi.fn()
    correctActualDates.mockResolvedValue({ error })
    renderForm({}, onFormComplete)

    // Act
    await clearPicker('Started')
    await act(() => userEvent.click(saveButton()))

    // Assert
    expect(errorMessage).toHaveBeenCalledWith(shown)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
    expect(within(document.body).getByText('203 - 26.3.4')).toBeInTheDocument()
  })

  it("marks the date the API's validation names", async () => {
    // Arrange
    correctActualDates.mockResolvedValue({
      error: problem(422, 'One or more validation errors occurred.', {
        'Sprints[0].Started': ['Started must be a valid moment.'],
      }),
    })
    renderForm()

    // Act
    await clearPicker('26.3.4 started')
    await act(() => userEvent.click(saveButton()))

    // Assert
    const message = await screen.findByText('Started must be a valid moment.')
    expect(errorMessage).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    const field = screen
      .getByLabelText('26.3.4 started')
      .closest('.ant-form-item')
    expect(field).toHaveClass('ant-form-item-has-error')
    expect(field).toContainElement(message)
  })
})
