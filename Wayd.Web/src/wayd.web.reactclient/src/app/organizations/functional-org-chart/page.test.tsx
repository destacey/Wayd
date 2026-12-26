import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import FunctionalOrgChartPage from './page'

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasClaim: () => true, hasPermissionClaim: () => true }),
}))

let mockFlagOn = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: () => ({ isEnabled: mockFlagOn, isLoading: false }),
}))

// The canvas needs a browser; what belongs here is what the page asks it to draw.
vi.mock('@/src/components/common/organization-chart', () => ({
  WaydOrganizationChart: ({
    data,
  }: {
    data: { nodes: { id: string; data: { name: string } }[] }
  }) => (
    <ul aria-label="Chart">
      {data.nodes.map((node) => (
        <li key={node.id}>{node.data.name}</li>
      ))}
    </ul>
  ),
}))

const mockChart = vi.hoisted(() => vi.fn())
vi.mock('@/src/store/features/organizations/team-api', () => ({
  useGetFunctionalOrganizationChartQuery: mockChart,
}))

const retail = { id: 'retail', key: 2, name: 'Retail', code: 'RETAIL' }
const wholesale = { id: 'wholesale', key: 3, name: 'Wholesale', code: 'WHOLE' }

const unit = (
  id: string,
  key: number,
  name: string,
  owner?: typeof retail,
) => ({
  id,
  key,
  name,
  type: { id: 1, name: 'Team' },
  owner: owner && { organization: owner, isSet: true },
  children: [],
})

const showChart = (...organization: ReturnType<typeof unit>[]) =>
  mockChart.mockReturnValue({ data: { organization }, isLoading: false })

const renderPage = async () => {
  await act(async () => {
    render(<FunctionalOrgChartPage />)
  })
}

const drawn = () =>
  screen.getAllByRole('listitem').map((node) => node.textContent)

const chooseOwner = async (label: string) => {
  await userEvent.click(
    screen.getByRole('combobox', { name: 'Business organization' }),
  )
  await userEvent.click(await screen.findByTitle(label))
}

describe('FunctionalOrgChartPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockFlagOn = true
    showChart(
      unit('atlas', 1, 'Atlas', retail),
      unit('borealis', 2, 'Borealis', wholesale),
    )
  })

  it('offers no owner to filter or group by when the server names none', async () => {
    // Arrange
    showChart(unit('atlas', 1, 'Atlas'))

    // Act
    await renderPage()

    // Assert
    expect(drawn()).toEqual(['Atlas'])
    expect(screen.queryByRole('combobox')).toBeNull()
    expect(screen.queryByRole('switch')).toBeNull()
  })

  it('offers no owner to filter or group by while the flag is off, whatever a cached chart names', async () => {
    // Arrange
    mockFlagOn = false

    // Act
    await renderPage()

    // Assert
    expect(drawn()).toEqual(['Atlas', 'Borealis'])
    expect(screen.queryByRole('combobox')).toBeNull()
    expect(screen.queryByRole('switch')).toBeNull()
  })

  it('draws only the teams the chosen organization owns', async () => {
    // Arrange
    await renderPage()

    // Act
    await chooseOwner('Retail (RETAIL)')

    // Assert
    expect(drawn()).toEqual(['Atlas'])
  })

  it('draws the owners too when grouped', async () => {
    // Arrange
    await renderPage()

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Group by business organization' }),
    )

    // Assert
    expect(drawn()).toEqual(['Retail', 'Wholesale', 'Atlas', 'Borealis'])
  })

  it("shows every team when another date's chart has none the chosen one owns", async () => {
    // Arrange
    await renderPage()
    await chooseOwner('Retail (RETAIL)')
    showChart(
      unit('borealis', 2, 'Borealis', wholesale),
      unit('cygnus', 3, 'Cygnus', wholesale),
    )

    // Act
    const date = screen.getByPlaceholderText('As of date')
    await userEvent.clear(date)
    await userEvent.type(date, '2027-01-01{Enter}')

    // Assert
    expect(drawn()).toEqual(['Borealis', 'Cygnus'])
  })
})
