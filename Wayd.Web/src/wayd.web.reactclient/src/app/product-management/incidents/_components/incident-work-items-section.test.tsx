import { fireEvent, render, screen } from '@testing-library/react'
import type { ItemType } from 'antd/es/menu/interface'
import type { ReactNode } from 'react'
import IncidentWorkItemsSection from './incident-work-items-section'

interface WorkItemsQueryState {
  data?: { workItems: { id: string; key: string }[] }
  isLoading?: boolean
  isFetching?: boolean
  isError?: boolean
}

let mockWorkItems: WorkItemsQueryState

vi.mock(
  import('@/src/store/features/product-management/incidents-api'),
  () =>
    ({
      useGetIncidentWorkItemsQuery: () => ({
        isLoading: false,
        isFetching: false,
        isError: false,
        refetch: vi.fn(),
        ...mockWorkItems,
      }),
    }) as unknown as typeof import('@/src/store/features/product-management/incidents-api'),
)

// The grid has its own suite; this stand-in renders the toolbar control and the
// row action the section hands it, so a test can tell whether each is offered.
vi.mock(
  import('@/src/components/common/work'),
  () =>
    ({
      WorkItemsGrid: ({
        workItems,
        viewSelector,
        getRowActions,
      }: {
        workItems: { id: string; key: string }[]
        viewSelector?: ReactNode
        getRowActions?: (workItem: unknown) => ItemType[]
      }) => (
        <div>
          {viewSelector}
          {workItems.map((workItem) =>
            getRowActions?.(workItem).map((action) => {
              const item = action as {
                key: string
                label: string
                disabled?: boolean
                onClick: () => void
              }
              return (
                <button
                  key={`${workItem.id}-${item.key}`}
                  type="button"
                  disabled={item.disabled}
                  onClick={item.onClick}
                >
                  {item.label}
                </button>
              )
            }),
          )}
        </div>
      ),
    }) as unknown as typeof import('@/src/components/common/work'),
)

// The dialogs are tested on their own; here only whether they open matters.
vi.mock(import('./manage-incident-work-items-form'), () => ({
  default: () => <div>Manage dialog</div>,
}))

vi.mock(import('./replace-incident-work-item-form'), () => ({
  default: () => <div>Replace dialog</div>,
}))

const linked = { workItems: [{ id: 'wi-1', key: 'WAYD-1' }] }

beforeEach(() => {
  mockWorkItems = { data: linked }
})

const renderSection = () =>
  render(
    <IncidentWorkItemsSection incidentId="incident-1" idOrKey="7" canManage />,
  )

describe('IncidentWorkItemsSection', () => {
  it('opens Manage work items on the current links', () => {
    // Arrange
    renderSection()

    // Act
    fireEvent.click(screen.getByTitle('Manage work items'))

    // Assert
    expect(screen.getByText('Manage dialog')).toBeInTheDocument()
  })

  it('opens Change linked work item on the current links', () => {
    // Arrange
    renderSection()

    // Act
    fireEvent.click(
      screen.getByRole('button', { name: 'Change linked work item' }),
    )

    // Assert
    expect(screen.getByText('Replace dialog')).toBeInTheDocument()
  })

  it.each<[string, WorkItemsQueryState]>([
    ['while they load', { data: undefined, isLoading: true, isFetching: true }],
    ['when they fail to load', { data: undefined, isError: true }],
  ])('offers neither dialog before any links arrive: %s', (_case, state) => {
    // Arrange
    mockWorkItems = state

    // Act
    renderSection()

    // Assert — with no rows there is nothing to change.
    expect(screen.getByTitle('Manage work items')).toBeDisabled()
    expect(
      screen.queryByRole('button', { name: 'Change linked work item' }),
    ).not.toBeInTheDocument()
  })

  it.each<[string, WorkItemsQueryState]>([
    ['while they reload', { data: linked, isFetching: true }],
    [
      'when a reload fails, leaving the list from before it',
      { data: linked, isError: true },
    ],
  ])('offers neither dialog on links not current: %s', (_case, state) => {
    // Arrange — both dialogs save the whole list of links, so one opened on
    // an empty or outdated list would unlink work items.
    mockWorkItems = state

    // Act
    renderSection()

    // Assert
    expect(screen.getByTitle('Manage work items')).toBeDisabled()
    expect(
      screen.getByRole('button', { name: 'Change linked work item' }),
    ).toBeDisabled()
  })
})
