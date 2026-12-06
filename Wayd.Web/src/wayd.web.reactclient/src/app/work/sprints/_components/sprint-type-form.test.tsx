import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import {
  SprintDetailsDto,
  SprintType,
  SprintTypeSource,
} from '@/src/services/api/wayd.schemas'
import SprintTypeForm from './sprint-type-form'
import { asCalendarDate } from '@/src/utils/calendar-date'

const setSprintType = vi.fn()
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
    useGetSprintTypesQuery: (() => ({
      data: [
        { id: 1, code: 'Standard', name: 'Standard', order: 1 },
        { id: 2, code: 'NonStandard', name: 'Non-standard', order: 2 },
      ],
    })) as unknown as typeof import('@/src/store/features/work-management/sprints-api')['useGetSprintTypesQuery'],
    useSetSprintTypeMutation: (() => [
      setSprintType,
      { isLoading: false },
    ]) as unknown as typeof import('@/src/store/features/work-management/sprints-api')['useSetSprintTypeMutation'],
  }),
)

const problem = (
  status: number,
  detail?: string,
  errors?: Record<string, string[]>,
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/sprints/sprint-1/sprint-type',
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
  end: asCalendarDate('2026-09-11'),
  team: { id: 't1', key: 14, name: 'Team Atlas', code: 'AT', type: 'Team' },
  overlapsPreviousSprint: false,
  overlapsNextSprint: false,
  teamDaysOff: [],
  workingDayHours: 8,
  teamIsActive: true,
  holidays: [],
  workingDays: [],
  sprintType: SprintType.NonStandard,
  sprintTypeSource: SprintTypeSource.PlanningInterval,
  canManageSprint: true,
  canStart: false,
  canComplete: false,
  canReopen: false,
}

const renderForm = (
  overrides: Partial<SprintDetailsDto> = {},
  onFormComplete = vi.fn(),
) =>
  render(
    <SprintTypeForm
      sprint={{ ...sprint, ...overrides }}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

describe('SprintTypeForm', () => {
  beforeEach(() => vi.clearAllMocks())

  it('starts on following the planning interval when the team set no type', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(
      screen.getByRole('radio', { name: /Follow the planning interval/ }),
    ).toBeChecked()
  })

  it('starts on the type the team set', () => {
    // Arrange / Act
    renderForm({ sprintTypeSource: SprintTypeSource.Team })

    // Assert
    expect(screen.getByRole('radio', { name: /^Non-standard/ })).toBeChecked()
  })

  it('saves the chosen type', async () => {
    // Arrange
    setSprintType.mockResolvedValue({ data: undefined })
    const onFormComplete = vi.fn()
    renderForm({}, onFormComplete)

    // Act
    await userEvent.click(screen.getByRole('radio', { name: /^Standard/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(setSprintType).toHaveBeenCalledWith({
      id: 'sprint-1',
      key: 201,
      sprintType: SprintType.Standard,
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('clears the team’s type to follow the planning interval again', async () => {
    // Arrange
    setSprintType.mockResolvedValue({ data: undefined })
    renderForm({ sprintTypeSource: SprintTypeSource.Team })

    // Act
    await userEvent.click(
      screen.getByRole('radio', { name: /Follow the planning interval/ }),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(setSprintType).toHaveBeenCalledWith({
      id: 'sprint-1',
      key: 201,
      sprintType: undefined,
    })
  })

  it.each([
    [
      'a 400 shows its detail',
      problem(400, 'Only members of the sprint’s team can change its sprint type.'),
      'Only members of the sprint’s team can change its sprint type.',
    ],
    [
      'a 422 shows its own messages',
      problem(422, 'One or more validation errors occurred.', {
        SprintType: ['The sprint type is not one the API knows.'],
      }),
      'The sprint type is not one the API knows.',
    ],
    [
      "a 500 shows the form's message",
      problem(500, 'NullReferenceException'),
      'An error occurred while saving the sprint type.',
    ],
  ])('reports a failure and stays open: %s', async (_, error, shown) => {
    // Arrange
    setSprintType.mockResolvedValue({ error })
    const onFormComplete = vi.fn()
    renderForm({}, onFormComplete)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(errorMessage).toHaveBeenCalledWith(shown)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
