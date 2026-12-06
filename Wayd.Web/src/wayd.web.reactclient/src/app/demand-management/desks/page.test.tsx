import React from 'react'
import { render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import IntakeDesksPage from './page'

vi.mock('@/src/components/common', () => ({
  PageTitle: ({
    title,
    actions,
  }: {
    title: string
    actions?: React.ReactNode
  }) => (
    <header>
      <h1>{title}</h1>
      {actions}
    </header>
  ),
}))

let mockClaims = new Set<string>()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasPermissionClaim: (claim: string) => mockClaims.has(claim),
  }),
}))

const mockError = vi.fn()

// Only the toasts the page shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMessage: (() => ({
      error: mockError,
      success: vi.fn(),
    })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
  }),
)

vi.mock('@/src/hooks', () => ({
  useDocumentTitle: vi.fn(),
}))

vi.mock('@/src/components/hoc', () => ({
  requireFeatureFlag: (Component: React.ComponentType<any>) => Component,
}))

// The grid has a suite of its own; render the key and name cells and the waiting text, found by id.
vi.mock('@/src/components/common/wayd-grid', () => ({
  WaydGrid: ({ columns, data }: { columns: any[]; data: any[] }) => {
    const column = (id: string) => columns.find((c) => c.id === id)
    return (
      <div data-testid="desks-grid">
        {(data ?? []).map((row) => (
          <div key={row.id}>
            {column('key').cell({ row: { original: row } })}
            {column('name').cell({ row: { original: row } })}
            <span>{column('waiting').accessorFn(row)}</span>
          </div>
        ))}
      </div>
    )
  },
}))

vi.mock('../_components/create-intake-desk-form', () => ({
  default: () => <div data-testid="create-desk-form" />,
}))

let mockDesks: any[] = []
let mockDesksError: unknown
vi.mock('@/src/store/features/demand-management/demand-management-api', () => ({
  useGetIntakeDesksQuery: () => ({
    data: mockDesks,
    error: mockDesksError,
    isLoading: false,
    refetch: vi.fn(),
  }),
  useGetIntakeDeskVisibilitiesQuery: () => ({ data: [] }),
}))

const desk = (overrides: Record<string, unknown> = {}) => ({
  id: 'd-1',
  key: 1,
  name: 'IT',
  description: 'Laptops',
  visibility: 'Open',
  isOpen: true,
  isRequesterSelectable: true,
  requesterMayAddParticipants: true,
  members: [{ employee: { id: 'e-1', key: 1, name: 'Avery' }, role: 'Agent' }],
  canManage: false,
  canAdminister: false,
  canDelete: false,
  ...overrides,
})

describe('IntakeDesksPage', () => {
  beforeEach(() => {
    mockClaims = new Set()
    mockDesks = []
    mockDesksError = undefined
    mockError.mockClear()
  })

  it('offers Create Desk only to the Demand Management Admin', () => {
    // Arrange
    mockClaims.add('Permissions.IntakeRequests.Administer')

    // Act
    render(<IntakeDesksPage />)

    // Assert
    expect(
      screen.getByRole('button', { name: 'Create Desk' }),
    ).toBeInTheDocument()
  })

  it('withholds Create Desk from everyone else', () => {
    // Arrange
    mockClaims.add('Permissions.IntakeRequests.View')

    // Act
    render(<IntakeDesksPage />)

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Create Desk' }),
    ).not.toBeInTheDocument()
  })

  it('links each desk key to its page', () => {
    // Arrange
    mockDesks = [desk({ id: 'd-7', key: 7, name: 'Security' })]

    // Act
    render(<IntakeDesksPage />)

    // Assert
    expect(screen.getByRole('link', { name: '7' })).toHaveAttribute(
      'href',
      '/demand-management/desks/7',
    )
  })

  it('flags a desk with no members and shows what waits on it where the server sent it', () => {
    // Arrange
    mockDesks = [
      desk({ id: 'd-1', name: 'Unowned', members: [], waiting: { count: 2 } }),
      desk({ id: 'd-2', name: 'Staffed' }),
    ]

    // Act
    render(<IntakeDesksPage />)

    // Assert
    expect(screen.getAllByText('No members')).toHaveLength(1)
    expect(screen.getByText('2 waiting')).toBeInTheDocument()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load desks.',
    ],
  ])('says why the list failed to load: %s', (_, error, shown) => {
    // Arrange
    mockDesksError = error

    // Act
    render(<IntakeDesksPage />)

    // Assert
    expect(mockError).toHaveBeenCalledWith(shown)
    expect(mockError).toHaveBeenCalledTimes(1)
  })
})
