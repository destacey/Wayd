import { act, render, screen } from '@testing-library/react'
import type { ReactNode } from 'react'
import { Suspense } from 'react'
import type { RecordSection } from '@/src/components/common/record'
import TeamOfTeamsDetailsPage from './page'

let mockSection = 'ownership'
vi.mock('next/navigation', () => ({
  notFound: vi.fn(),
  usePathname: () => '/organizations/team-of-teams/14',
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams({ section: mockSection }),
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasClaim: () => true, hasPermissionClaim: () => true }),
}))

let mockFlagOn = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: (name: string) => ({
    isEnabled:
      name === 'team-capacity-management' ||
      (name === 'business-organizations' && mockFlagOn),
    isLoading: false,
  }),
}))

// The layout has its own suite; what belongs here is what the page gives it.
vi.mock('@/src/components/common/record', () => ({
  RecordLayout: ({
    sections,
    sectionActions,
    children,
  }: {
    sections: RecordSection[]
    sectionActions?: ReactNode
    children: (section: string) => ReactNode
  }) => (
    <>
      <ul>
        {sections.map(({ id, label }) => (
          <li key={id}>{label}</li>
        ))}
      </ul>
      <header>{sectionActions}</header>
      {children(mockSection)}
    </>
  ),
}))

vi.mock('@/src/app/organizations/_components/ownership', () => ({
  RecordOwnerSection: ({ subject }: { subject: { subjectId: string } }) => (
    <div>{`Owners of ${subject.subjectId}`}</div>
  ),
  ChangeRecordOwnerButton: ({
    subject,
  }: {
    subject: { subjectId: string }
  }) => <button type="button">{`Change Owner of ${subject.subjectId}`}</button>,
}))

vi.mock(
  '@/src/app/product-management/products/_components/use-can-view-team-products',
  () => ({ default: () => false }),
)

// Both read their zone once, as the real ones do for the range they open on.
const mockZone = vi.hoisted(() => async () => {
  const { useState } = await vi.importActual<typeof import('react')>('react')
  const Zone = ({ timeZone }: { timeZone?: string }) => {
    const [openedIn] = useState(timeZone)
    return <div>{`Capacity in ${openedIn ?? "the viewer's zone"}`}</div>
  }
  return { default: Zone }
})
vi.mock(
  import('@/src/app/organizations/_components/team-capacity/team-capacity'),
  () => mockZone(),
)
vi.mock(import('@/src/app/organizations/_components/capacity-report'), () =>
  mockZone(),
)

const mockTeam = vi.hoisted(() => vi.fn())
const mockOperatingModels = vi.hoisted(() => vi.fn())
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetTeamOfTeamsDetailsQuery: mockTeam,
      useGetTeamOfTeamsMembershipsQuery: () => ({}),
      useGetTeamOfTeamsRisksQuery: () => ({}),
      useGetTeamOfTeamsOperatingModelsQuery: mockOperatingModels,
      useGetTeamOfTeamsActivitiesQuery: () => ({}),
      useLazyGetTeamOfTeamsActivitiesQuery: () => [vi.fn()],
    }) as unknown as typeof import('@/src/store/features/organizations/team-api'),
)

const renderPage = async (owner: unknown) => {
  mockTeam.mockReturnValue({
    data: {
      id: 'team-1',
      key: 14,
      name: 'Atlas',
      code: 'ATL',
      isActive: true,
      owner,
    },
    refetch: vi.fn(),
  })
  const params = Object.assign(Promise.resolve({ key: '14' }), {
    status: 'fulfilled',
    value: { key: '14' },
  })
  const page = () => (
    <Suspense fallback={null}>
      <TeamOfTeamsDetailsPage params={params} />
    </Suspense>
  )
  const { rerender } = await act(async () => render(page()))
  return { rerender: () => act(async () => rerender(page())) }
}

beforeEach(() => {
  mockSection = 'ownership'
  mockOperatingModels.mockReturnValue({})
})

describe('TeamOfTeamsDetailsPage ownership', () => {
  beforeEach(() => {
    mockFlagOn = true
  })

  it('shows the owners of the team, and offers to change them', async () => {
    // Act
    await renderPage({
      organization: { id: 'retail', key: 2, name: 'Retail', code: 'RETAIL' },
      isSet: true,
    })

    // Assert
    expect(screen.getByText('Ownership')).toBeInTheDocument()
    expect(screen.getByText('Owners of team-1')).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Change Owner of team-1' }),
    ).toBeInTheDocument()
  })

  it('has no such section while the flag is off, whatever a cached team names', async () => {
    // Arrange
    mockFlagOn = false

    // Act
    await renderPage({
      organization: { id: 'retail', key: 2, name: 'Retail', code: 'RETAIL' },
      isSet: true,
    })

    // Assert
    expect(screen.getByText('Team Memberships')).toBeInTheDocument()
    expect(screen.queryByText('Ownership')).toBeNull()
    expect(screen.queryByText('Owners of team-1')).toBeNull()
    expect(screen.queryByRole('button', { name: /Change Owner/ })).toBeNull()
  })

  it('has no such section when the server names no owner', async () => {
    // Act
    await renderPage(null)

    // Assert
    expect(screen.getByText('Team Memberships')).toBeInTheDocument()
    expect(screen.queryByText('Ownership')).toBeNull()
    expect(screen.queryByText('Owners of team-1')).toBeNull()
    expect(screen.queryByRole('button', { name: /Change Owner/ })).toBeNull()
  })
})

describe.each(['capacity', 'capacity-report'])(
  'TeamOfTeamsDetailsPage %s',
  (section) => {
    beforeEach(() => {
      mockSection = section
    })

    it("counts days in the current operating model's time zone", async () => {
      // Arrange
      mockOperatingModels.mockReturnValue({
        data: [
          { isCurrent: false, timeZone: 'America/Chicago' },
          { isCurrent: true, timeZone: 'Pacific/Auckland' },
        ],
        isLoading: false,
      })

      // Act
      await renderPage(null)

      // Assert
      expect(
        await screen.findByText('Capacity in Pacific/Auckland'),
      ).toBeInTheDocument()
      expect(mockOperatingModels).toHaveBeenLastCalledWith('team-1', {
        skip: false,
      })
    })

    it('opens afresh when the time zone changes', async () => {
      // Arrange
      const inZone = (timeZone: string) => ({
        data: [{ isCurrent: true, timeZone }],
        isLoading: false,
      })
      mockOperatingModels.mockReturnValue(inZone('America/Chicago'))
      const { rerender } = await renderPage(null)
      await screen.findByText('Capacity in America/Chicago')

      // Act
      mockOperatingModels.mockReturnValue(inZone('Pacific/Auckland'))
      await rerender()

      // Assert
      expect(
        await screen.findByText('Capacity in Pacific/Auckland'),
      ).toBeInTheDocument()
    })

    it('waits for the time zone, which decides the range it opens on', async () => {
      // Arrange
      mockOperatingModels.mockReturnValue({ data: undefined, isLoading: true })

      // Act
      await renderPage(null)

      // Assert
      expect(screen.queryByText(/^Capacity in/)).toBeNull()
    })

    it.each([
      ['there are no operating models', { data: [], isLoading: false }],
      [
        'the operating models fail to load',
        { data: undefined, isLoading: false, isError: true },
      ],
    ])("falls back to the viewer's zone when %s", async (_, result) => {
      // Arrange
      mockOperatingModels.mockReturnValue(result)

      // Act
      await renderPage(null)

      // Assert
      expect(
        await screen.findByText("Capacity in the viewer's zone"),
      ).toBeInTheDocument()
    })
  },
)
