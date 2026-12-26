import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import TeamListPage from './page'

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasClaim: () => true,
    hasPermissionClaim: () => true,
  }),
}))

let mockFlagOn = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: () => ({ isEnabled: mockFlagOn, isLoading: false }),
  useAppDispatch: (() => vi.fn()) as never,
  useAppSelector: (() => false) as never,
}))

vi.mock('@/src/app/organizations/_components/create-team-form', () => ({
  ModalCreateTeamForm: () => null,
}))

const ownedBy = (id: string, key: number, name: string) => ({
  organization: { id, key, name, code: id.toUpperCase() },
  isSet: true,
})
const team = (id: string, key: number, owner: unknown) => ({
  id,
  key,
  name: id,
  code: id.toUpperCase(),
  type: 'Team',
  isActive: true,
  owner,
})

vi.mock('@/src/store/features/organizations/team-api', () => ({
  useGetTeamsQuery: () => ({
    data: [
      team('atlas', 1, ownedBy('north', 5, 'Stores')),
      team('borealis', 2, ownedBy('south', 6, 'Stores')),
    ],
    isLoading: false,
    refetch: vi.fn(),
  }),
}))

const renderPage = async () => {
  await act(async () => {
    render(<TeamListPage />)
  })
}

describe('TeamListPage', () => {
  beforeEach(() => {
    mockFlagOn = true
    window.localStorage.clear()
  })

  it('shows each team with the business organization that owns it', async () => {
    // Act
    await renderPage()

    // Assert
    expect(
      screen
        .getAllByRole('link', { name: 'Stores' })
        .map((link) => link.getAttribute('href')),
    ).toEqual([
      '/organizations/business-organizations/5',
      '/organizations/business-organizations/6',
    ])
  })

  it('groups by owner, keeping apart two that share a name', async () => {
    // Arrange
    await renderPage()
    expect(screen.queryByText(/Stores \(NORTH\)/)).toBeNull()
    await userEvent.click(screen.getByRole('button', { name: 'control' }))

    // Act
    await userEvent.click(
      await screen.findByText('Group by Business Organization'),
    )

    // Assert
    expect(screen.getByText(/Stores \(NORTH\)/)).toBeInTheDocument()
    expect(screen.getByText(/Stores \(SOUTH\)/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'atlas' })).toBeInTheDocument()
    expect(
      window.localStorage.getItem('organizations-teams-group-by-owner'),
    ).toBe('true')
  })

  it('has no owner to show or group by while business organizations are off', async () => {
    // Arrange
    mockFlagOn = false
    window.localStorage.setItem('organizations-teams-group-by-owner', 'true')

    // Act
    await renderPage()
    await userEvent.click(screen.getByRole('button', { name: 'control' }))

    // Assert
    expect(screen.queryByText('Business Organization')).toBeNull()
    expect(screen.queryByText('Group by Business Organization')).toBeNull()
    expect(screen.getByText('Include Inactive')).toBeInTheDocument()
  })
})
