import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ManageIncidentWorkItemsForm from './manage-incident-work-items-form'

const manageWorkItems = vi.fn()
const linked = { workItems: [{ id: 'wi-1', key: 'WAYD-1' }] }
let mockLinks: { data?: unknown; isFetching?: boolean; isError?: boolean }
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
    hasPermissionClaim: (permission: string) =>
      permission === 'Permissions.Incidents.Update',
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/product-management/incidents-api'),
  () =>
    ({
      useGetIncidentWorkItemsQuery: () => ({
        isFetching: false,
        isError: false,
        ...mockLinks,
      }),
      useManageIncidentWorkItemsMutation: () => [manageWorkItems],
    }) as unknown as typeof import('@/src/store/features/product-management/incidents-api'),
)

vi.mock(
  import('@/src/store/features/work-management/workspace-api'),
  () =>
    ({
      useSearchWorkItemsQuery: () => ({ data: [], isFetching: false }),
    }) as unknown as typeof import('@/src/store/features/work-management/workspace-api'),
)

// The transfer grid has its own suite and needs a layout jsdom lacks.
vi.mock(import('@/src/components/common/wayd-grid-transfer'), () => ({
  default: (() => (
    <div />
  )) as unknown as typeof import('@/src/components/common/wayd-grid-transfer').default,
}))

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <ManageIncidentWorkItemsForm
      incidentId="incident-1"
      idOrKey="7"
      onFormComplete={onFormComplete}
      onFormCancel={() => {}}
    />,
  )
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('ManageIncidentWorkItemsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockLinks = { data: linked }
    manageWorkItems.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('saves the linked work items and closes', async () => {
    // Arrange
    const { onFormComplete } = renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(manageWorkItems).toHaveBeenCalledWith({
      incidentId: 'incident-1',
      workItemIds: ['wi-1'],
    })
  })

  it.each(
    failedSubmits(
      'An error occurred while managing the work items. Please try again.',
    ),
  )('%s', async (_case, error, toast) => {
    // Arrange
    manageWorkItems.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = renderForm()

    // Act
    await clickSave()

    // Assert — one toast, and the dialog stays open to try again.
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(manageWorkItems).toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each([
    ['while the links reload', { data: linked, isFetching: true }],
    ['after the reload fails', { data: linked, isError: true }],
    ['before the links arrive', { isFetching: true }],
  ])('will not save %s, since it sends the whole list', async (_, links) => {
    // Arrange
    mockLinks = links

    // Act
    renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('saves from links that are current', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })
})
