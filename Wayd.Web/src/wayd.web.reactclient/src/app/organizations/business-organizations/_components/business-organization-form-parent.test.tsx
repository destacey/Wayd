import { act, render, screen } from '@testing-library/react'
import type { BusinessOrganizationTreeDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate, CalendarDate } from '@/src/utils/calendar-date'
import BusinessOrganizationForm from './business-organization-form'

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => true }),
}))

vi.mock('@/src/components/common/markdown', () => ({
  MarkdownEditor: () => null,
}))

const PLANNED_START = asCalendarDate('2099-04-01')

const mockTreeOn = vi.hoisted(() => vi.fn())
vi.mock(
  '@/src/store/features/organizations/business-organizations-api',
  () => ({
    useCreateBusinessOrganizationMutation: () => [vi.fn()],
    useUpdateBusinessOrganizationMutation: () => [vi.fn()],
    useGetBusinessOrganizationLevelLabelsQuery: () => ({ data: [] }),
    useGetBusinessOrganizationTreeQuery: mockTreeOn,
  }),
)

const treeOn = (asAt?: CalendarDate): BusinessOrganizationTreeDto => ({
  asAt: asAt ?? asCalendarDate('2026-12-22'),
  maxLevels: 7,
  organizations: [
    { id: 'company', key: 1, code: 'ACME', name: 'Acme', level: 1 },
    ...(asAt && asAt >= PLANNED_START
      ? [
          {
            id: 'planned',
            key: 2,
            code: 'NEXT',
            name: 'Next',
            parentId: 'company',
            level: 2,
          },
        ]
      : []),
  ],
})

describe('BusinessOrganizationForm with its parent picker', () => {
  it("keeps a parent that is still planned when today's tree is already loaded", async () => {
    // Arrange
    mockTreeOn.mockImplementation((asAt?: CalendarDate) => ({
      currentData: treeOn(asAt),
      isFetching: false,
      refetch: vi.fn(),
    }))

    // Act
    await act(async () => {
      render(
        <BusinessOrganizationForm
          parent={{ id: 'planned', startsOn: PLANNED_START }}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      )
    })

    // Assert
    expect(screen.getByText('Next (NEXT)')).toBeInTheDocument()
  })
})
