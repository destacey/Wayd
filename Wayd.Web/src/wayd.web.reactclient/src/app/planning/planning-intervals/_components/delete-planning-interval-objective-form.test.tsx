import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeletePlanningIntervalObjectiveForm, {
  type DeletePlanningIntervalObjectiveFormProps,
} from './delete-planning-interval-objective-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/planning/planning-interval-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeletePlanningIntervalObjectiveMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/planning/planning-interval-api').useDeletePlanningIntervalObjectiveMutation,
  }),
)

// Only what the form reads; the rest of the objective is not shown.
const objective = {
  id: 'obj-1',
  key: 12,
  name: 'Ship the billing API',
  planningInterval: { id: 'pi-1', key: 4 },
  team: { id: 'team-1' },
} as unknown as DeletePlanningIntervalObjectiveFormProps['objective']

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/planning/planning-intervals/pi-1/objectives/obj-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormSave = vi.fn()
  render(
    <DeletePlanningIntervalObjectiveForm
      objective={objective}
      onFormSave={onFormSave}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormSave }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeletePlanningIntervalObjectiveForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the objective and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormSave } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormSave).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith({
      planningIntervalId: 'pi-1',
      planningIntervalKey: 4,
      objectiveId: 'obj-1',
      objectiveKey: 12,
      teamId: 'team-1',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted PI objective.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'A completed objective cannot be deleted.'),
      'A completed objective cannot be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the objective.',
    ],
  ])('stays open when the delete fails: %s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockResolvedValue({ error })
    const { onFormSave } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormSave).not.toHaveBeenCalled()
  })
})
