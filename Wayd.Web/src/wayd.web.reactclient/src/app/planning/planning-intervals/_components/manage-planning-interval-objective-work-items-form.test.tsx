import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import ManagePlanningIntervalObjectiveWorkItemsForm from './manage-planning-interval-objective-work-items-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The form asks for no permission; the hook still reads the auth context.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

// The transfer grid has its own suite; this one is about saving.
vi.mock(import('@/src/components/common/wayd-grid-transfer'), () => ({
  default: (() =>
    null) as unknown as typeof import('@/src/components/common/wayd-grid-transfer').default,
}))

vi.mock(
  import('@/src/store/features/work-management/workspace-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useSearchWorkItemsQuery: (() => ({
      data: [],
      isFetching: false,
    })) as unknown as typeof import('@/src/store/features/work-management/workspace-api').useSearchWorkItemsQuery,
  }),
)

const mockManage = vi.fn()
vi.mock(
  import('@/src/store/features/planning/planning-interval-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetPlanningIntervalObjectiveQuery: (() => ({
      data: { id: 'obj-1', planningInterval: { id: 'pi-1' } },
    })) as unknown as typeof import('@/src/store/features/planning/planning-interval-api').useGetPlanningIntervalObjectiveQuery,
    useGetObjectiveWorkItemsQuery: (() => ({
      data: { workItems: [] },
      isLoading: false,
      isError: false,
    })) as unknown as typeof import('@/src/store/features/planning/planning-interval-api').useGetObjectiveWorkItemsQuery,
    useManageObjectiveWorkItemsMutation: (() => [
      mockManage,
    ]) as unknown as typeof import('@/src/store/features/planning/planning-interval-api').useManageObjectiveWorkItemsMutation,
  }),
)

/** A mutation call's result, as RTK Query returns it: awaitable or unwrappable. */
const settled = (outcome: { data: null } | { error: unknown }) => {
  const unwrap = () =>
    'error' in outcome
      ? Promise.reject(outcome.error)
      : Promise.resolve(outcome.data)
  return Object.assign(Promise.resolve(outcome), { unwrap })
}

const conflict: ApiResponseError = {
  kind: 'api-response',
  status: 409,
  url: '/api/planning/planning-intervals/pi-1/objectives/obj-1/work-items',
  headers: {},
  detail: 'The objective was changed by someone else.',
}

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <ManagePlanningIntervalObjectiveWorkItemsForm
      planningIntervalKey={4}
      objectiveKey={12}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const save = () => userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('ManagePlanningIntervalObjectiveWorkItemsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('saves the work items and completes', async () => {
    // Arrange
    mockManage.mockReturnValue(settled({ data: null }))
    const { onFormComplete } = renderForm()

    // Act
    await save()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockManage).toHaveBeenCalledWith({
      request: {
        planningIntervalId: 'pi-1',
        objectiveId: 'obj-1',
        workItemIds: [],
      },
      cacheKey: '12',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully updated objective work items.',
    )
  })

  it('stays open and shows the failure instead of claiming success', async () => {
    // Arrange
    mockManage.mockReturnValue(settled({ error: conflict }))
    const { onFormComplete } = renderForm()

    // Act
    await save()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'The objective was changed by someone else.',
      ),
    )
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
