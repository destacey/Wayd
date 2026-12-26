import { act, render, screen } from '@testing-library/react'
import type { ReactNode } from 'react'
import { Suspense } from 'react'
import type { RecordSection } from '@/src/components/common/record'
import TeamDetailsPage from './page'

vi.mock('next/navigation', () => ({
  notFound: vi.fn(),
  usePathname: () => '/organizations/teams/14',
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams('section=ownership'),
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasClaim: () => true, hasPermissionClaim: () => true }),
}))

let mockFlagOn = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: (name: string) => ({
    isEnabled: name === 'business-organizations' && mockFlagOn,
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
      {children('ownership')}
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

vi.mock(
  import('@/src/store/features/common/metrics-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetMetricSetQuery: () => ({}),
    }) as unknown as typeof import('@/src/store/features/common/metrics-api'),
)

const mockTeam = vi.hoisted(() => vi.fn())
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetTeamDetailsQuery: mockTeam,
      useGetTeamHasEverBeenScrumQuery: () => ({}),
      useGetTeamMembershipsQuery: () => ({}),
      useGetTeamRisksQuery: () => ({}),
      useGetTeamActivitiesQuery: () => ({}),
      useLazyGetTeamActivitiesQuery: () => [vi.fn()],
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
  await act(async () => {
    render(
      <Suspense fallback={null}>
        <TeamDetailsPage params={params} />
      </Suspense>,
    )
  })
}

describe('TeamDetailsPage ownership', () => {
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
