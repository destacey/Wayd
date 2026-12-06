import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import {
  IsoDayOfWeek,
  SprintDetailsDto,
  SprintType,
  SprintTypeSource,
} from '@/src/services/api/wayd.schemas'
import SprintTeamDaysOffForm, {
  alreadyOff,
  sprintPlannedDays,
} from './sprint-team-days-off-form'
import { asCalendarDate } from '@/src/utils/calendar-date'

const setTeamDaysOff = vi.fn()
const errorMessage = vi.fn()
const successMessage = vi.fn()

// Only the toasts the form shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: errorMessage,
    success: successMessage,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

vi.mock(
  import('@/src/store/features/work-management/sprints-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useSetSprintTeamDaysOffMutation: (() => [
      setTeamDaysOff,
      { isLoading: false },
    ]) as unknown as typeof import('@/src/store/features/work-management/sprints-api')['useSetSprintTeamDaysOffMutation'],
  }),
)

const problem = (
  status: number,
  detail?: string,
  errors?: Record<string, string[]>,
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/sprints/sprint-1/team-days-off',
  headers: {},
  detail,
  errors,
})

const sprint: SprintDetailsDto = {
  id: 'sprint-1',
  key: 201,
  name: '26.3.2',
  state: { id: 1, name: 'Future' },
  start: asCalendarDate('2026-08-31'),
  end: asCalendarDate('2026-09-04'),
  team: { id: 't1', key: 14, name: 'Team Atlas', code: 'AT', type: 'Team' },
  overlapsPreviousSprint: false,
  overlapsNextSprint: false,
  teamDaysOff: [{ date: asCalendarDate('2026-09-02'), percentOff: 100 }],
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

describe('sprintPlannedDays', () => {
  it('lists every planned day, first to last', () => {
    // Act
    const days = sprintPlannedDays(sprint)

    // Assert
    expect(days).toEqual([
      '2026-08-31',
      '2026-09-01',
      '2026-09-02',
      '2026-09-03',
      '2026-09-04',
    ])
  })
})

describe('SprintTeamDaysOffForm', () => {
  beforeEach(() => vi.clearAllMocks())

  it('starts from the sprint’s days off and saves the chosen days in date order', async () => {
    // Arrange
    setTeamDaysOff.mockResolvedValue({ data: undefined })
    const onFormComplete = vi.fn()
    render(
      <SprintTeamDaysOffForm
        sprint={sprint}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
    expect(
      screen.getByRole('checkbox', { name: 'Wed, Sep 2, 2026' }),
    ).toBeChecked()

    // Act
    await userEvent.click(
      screen.getByRole('checkbox', { name: 'Mon, Aug 31, 2026' }),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(setTeamDaysOff).toHaveBeenCalledWith({
      id: 'sprint-1',
      key: 201,
      teamDaysOff: [
        { date: '2026-08-31', percentOff: 100 },
        { date: '2026-09-02', percentOff: 100 },
      ],
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('offers no part days without allowPartDays, and keeps a part day already set', async () => {
    // Arrange
    setTeamDaysOff.mockResolvedValue({ data: undefined })
    render(
      <SprintTeamDaysOffForm
        sprint={{
          ...sprint,
          teamDaysOff: [{ date: asCalendarDate('2026-09-02'), percentOff: 25 }],
        }}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )
    expect(screen.queryByText('Half day')).not.toBeInTheDocument()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(setTeamDaysOff).toHaveBeenCalledWith(
      expect.objectContaining({
        teamDaysOff: [{ date: '2026-09-02', percentOff: 25 }],
      }),
    )
  })

  it.each([false, true])(
    'saves a stored day too small for a quarter hour unchanged, part days allowed: %p',
    async (allowPartDays) => {
      // Arrange — 1% of an 8-hour day is under five minutes
      setTeamDaysOff.mockResolvedValue({ data: undefined })
      render(
        <SprintTeamDaysOffForm
          sprint={{
            ...sprint,
            teamDaysOff: [
              { date: asCalendarDate('2026-09-02'), percentOff: 1 },
            ],
          }}
          allowPartDays={allowPartDays}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      )
      const save = screen.getByRole('button', { name: 'Save' })
      expect(save).toBeEnabled()

      // Act
      await userEvent.click(save)

      // Assert
      expect(setTeamDaysOff).toHaveBeenCalledWith(
        expect.objectContaining({
          teamDaysOff: [{ date: '2026-09-02', percentOff: 1 }],
        }),
      )
    },
  )

  it('saves a half day and hours of a day as the share of the working day', async () => {
    // Arrange
    setTeamDaysOff.mockResolvedValue({ data: undefined })
    render(
      <SprintTeamDaysOffForm
        sprint={sprint}
        allowPartDays
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )
    await userEvent.click(
      screen.getByRole('checkbox', { name: 'Thu, Sep 3, 2026' }),
    )

    // Act — half of the 2nd, and 2 of the 3rd's 8 hours
    const wednesday = screen.getByRole('radiogroup', {
      name: 'How much of Wed, Sep 2, 2026 the team is off',
    })
    await userEvent.click(within(wednesday).getByText('Half day'))
    const thursday = screen.getByRole('radiogroup', {
      name: 'How much of Thu, Sep 3, 2026 the team is off',
    })
    await userEvent.click(within(thursday).getByText('Hours'))
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
    await userEvent.type(
      screen.getByRole('spinbutton', {
        name: 'Hours the team is off on Thu, Sep 3, 2026',
      }),
      '2',
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(setTeamDaysOff).toHaveBeenCalledWith(
      expect.objectContaining({
        teamDaysOff: [
          { date: '2026-09-02', percentOff: 50 },
          { date: '2026-09-03', percentOff: 25 },
        ],
      }),
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      problem(400, 'Only members of the sprint’s team can change its team days off.'),
      'Only members of the sprint’s team can change its team days off.',
    ],
    [
      'a 422 shows its own messages',
      problem(422, 'One or more validation errors occurred.', {
        'TeamDaysOff[0].PercentOff': ['Percent off must be between 1 and 100.'],
      }),
      'Percent off must be between 1 and 100.',
    ],
    [
      "a 500 shows the form's message",
      problem(500, 'NullReferenceException'),
      'An error occurred while saving the team days off.',
    ],
  ])('reports a failure and stays open: %s', async (_, error, shown) => {
    // Arrange
    setTeamDaysOff.mockResolvedValue({ error })
    const onFormComplete = vi.fn()
    render(
      <SprintTeamDaysOffForm
        sprint={sprint}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(errorMessage).toHaveBeenCalledWith(shown)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})

describe('alreadyOff', () => {
  // Monday 31 August to Friday 4 September, worked Monday to Thursday, with
  // Monday a holiday.
  const withCalendar: SprintDetailsDto = {
    ...sprint,
    holidays: [asCalendarDate('2026-08-31')],
    workingDays: [
      IsoDayOfWeek.Monday,
      IsoDayOfWeek.Tuesday,
      IsoDayOfWeek.Wednesday,
      IsoDayOfWeek.Thursday,
    ],
  }

  it.each([
    [asCalendarDate('2026-08-31'), 'Holiday'],
    [asCalendarDate('2026-09-04'), 'Not a working day'],
    [asCalendarDate('2026-09-01'), undefined],
  ])('says %s is %p', (day, expected) => {
    // Act
    const reason = alreadyOff(withCalendar, day)

    // Assert
    expect(reason).toBe(expected)
  })

  it('shows a holiday and a non-working day without letting them be chosen', async () => {
    // Arrange
    setTeamDaysOff.mockResolvedValue({ data: undefined })
    render(
      <SprintTeamDaysOffForm
        sprint={{ ...withCalendar, teamDaysOff: [] }}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    const holiday = screen.getByRole('checkbox', { name: /Mon, Aug 31, 2026/ })
    const friday = screen.getByRole('checkbox', { name: /Fri, Sep 4, 2026/ })

    // Assert
    expect(holiday).toBeDisabled()
    expect(friday).toBeDisabled()
    expect(screen.getByText(/· Holiday/)).toBeInTheDocument()
    expect(screen.getByText(/· Not a working day/)).toBeInTheDocument()
    expect(
      screen.getByRole('checkbox', { name: 'Tue, Sep 1, 2026' }),
    ).toBeEnabled()
  })
})
