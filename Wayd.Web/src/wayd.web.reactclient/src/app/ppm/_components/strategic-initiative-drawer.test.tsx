import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { StrategicInitiativeDetailsDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import StrategicInitiativeDrawer from './strategic-initiative-drawer'

// antd's Drawer needs Next's server-side AsyncLocalStorage, which jsdom has no runtime for.
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    Drawer: (({ children }: { children: React.ReactNode }) => (
      <div>{children}</div>
    )) as unknown as typeof actual.Drawer,
  }
})

vi.mock(import('@/src/components/common/links/links-card'), () => ({
  default: () => <></>,
}))

vi.mock(
  import('@/src/components/contexts/auth'),
  () =>
    ({
      default: () => ({ hasPermissionClaim: () => true }),
    }) as unknown as typeof import('@/src/components/contexts/auth'),
)

vi.mock(
  import('@/src/components/contexts/messaging'),
  () =>
    ({
      useMessage: () => ({ error: vi.fn() }),
    }) as unknown as typeof import('@/src/components/contexts/messaging'),
)

const mockInitiative = vi.hoisted(() => vi.fn())
vi.mock(
  import('@/src/store/features/ppm/strategic-initiatives-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetStrategicInitiativeQuery: mockInitiative,
    }) as unknown as typeof import('@/src/store/features/ppm/strategic-initiatives-api'),
)

describe('StrategicInitiativeDrawer', () => {
  it('shows the timeline once midnight passes on the start day', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 11)
    const data = {
      id: 'si-1',
      key: 4,
      name: 'Atlas',
      status: { id: 1, name: 'Active' },
      portfolio: { id: 'pf-1', key: 7, name: 'Core Platform' },
      strategicInitiativeSponsors: [],
      strategicInitiativeOwners: [],
      start: asCalendarDate('2026-11-11'),
      end: asCalendarDate('2026-11-30'),
    } as unknown as StrategicInitiativeDetailsDto
    mockInitiative.mockReturnValue({ data, isLoading: false })
    render(
      <StrategicInitiativeDrawer
        strategicInitiativeKey={4}
        drawerOpen
        onDrawerClose={vi.fn()}
      />,
    )
    const before = screen.queryByText(/^Day /)

    // Act
    passMidnight()

    // Assert
    expect(before).toBeNull()
    expect(screen.getByText(/^Day 2 of 20 /)).toBeInTheDocument()
  })
})
