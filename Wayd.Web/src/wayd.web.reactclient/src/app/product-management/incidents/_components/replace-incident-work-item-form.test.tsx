import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { WorkItemListDto } from '@/src/services/api/wayd.schemas'
import ReplaceIncidentWorkItemForm from './replace-incident-work-item-form'

const manageWorkItems = vi.fn()
const linked = { workItems: [{ id: 'wi-1', key: 'WAYD-1' }] }
let mockLinks: { data?: unknown; isFetching?: boolean; isError?: boolean }

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: vi.fn(),
    error: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/product-management/incidents-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetIncidentWorkItemsQuery: (() => ({
      isFetching: false,
      isError: false,
      ...mockLinks,
    })) as unknown as typeof import('@/src/store/features/product-management/incidents-api').useGetIncidentWorkItemsQuery,
    useManageIncidentWorkItemsMutation: (() => [
      manageWorkItems,
    ]) as unknown as typeof import('@/src/store/features/product-management/incidents-api').useManageIncidentWorkItemsMutation,
  }),
)

vi.mock(
  import('@/src/store/features/work-management/workspace-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useSearchWorkItemsQuery: (() => ({
      data: [{ id: 'wi-2', key: 'WAYD-2', title: 'The real cause' }],
      isFetching: false,
    })) as unknown as typeof import('@/src/store/features/work-management/workspace-api').useSearchWorkItemsQuery,
  }),
)

const renderAndPick = async () => {
  render(
    <ReplaceIncidentWorkItemForm
      incidentId="incident-1"
      idOrKey="7"
      workItem={{ id: 'wi-1', key: 'WAYD-1' } as WorkItemListDto}
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )
  await userEvent.type(screen.getByRole('textbox'), 'cause')
  await userEvent.click(await screen.findByRole('radio', {}, { timeout: 2000 }))
}

describe('ReplaceIncidentWorkItemForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockLinks = { data: linked }
    manageWorkItems.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('saves a replacement picked from links that are current', async () => {
    // Arrange / Act
    await renderAndPick()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
  })

  it.each([
    ['while the links reload', { data: linked, isFetching: true }],
    ['after the reload fails', { data: linked, isError: true }],
  ])('will not save %s, since it sends the whole list', async (_, links) => {
    // Arrange
    mockLinks = links

    // Act
    await renderAndPick()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })
})
