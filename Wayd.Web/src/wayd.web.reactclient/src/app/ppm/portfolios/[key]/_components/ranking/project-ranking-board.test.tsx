import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactElement } from 'react'
import type {
  PortfolioRankingScoreboardDto,
  ProjectListDto,
} from '@/src/services/api/wayd.schemas'
import type { GridColumnContext } from '@/src/components/common/wayd-grid'
import ProjectRankingBoard from './project-ranking-board'

const mockGrid = vi.fn()
vi.mock('@/src/components/common/wayd-grid', async (importOriginal) => ({
  ...(await importOriginal<
    typeof import('@/src/components/common/wayd-grid')
  >()),
  WaydGrid: (props: unknown) => {
    mockGrid(props)
    return <div data-testid="grid" />
  },
}))

vi.mock('@/src/store/features/ppm/project-scores-api', () => ({
  useGetProjectScoringContextQuery: () => ({
    currentData: undefined,
    isFetching: false,
  }),
}))

vi.mock('@/src/store/features/ppm/portfolios-api', () => ({
  useMovePortfolioProjectRanksMutation: () => [vi.fn()],
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: vi.fn() }),
}))

vi.mock('@/src/app/ppm/_components/project-drawer', () => ({
  default: () => null,
}))

vi.mock(
  '@/src/app/ppm/projects/_components/scoring/record-project-score-form',
  () => ({ default: () => null }),
)

type Column = {
  id: string
  accessorFn?: (project: ProjectListDto) => unknown
  cell?: (props: {
    row: { original: ProjectListDto }
    getValue: () => unknown
  }) => ReactElement
}

const project = (id: string, name: string) =>
  ({
    id,
    key: name.toUpperCase(),
    name,
    rank: 1,
    canManageProject: false,
  }) as unknown as ProjectListDto

const stale = project('stale', 'Stale')
const fresh = project('fresh', 'Fresh')

// Version 2 is current; the stale project was scored on version 1, whose criteria have their own ids.
const scoreboard = {
  scoringModel: {
    criteria: [
      { id: 'bv-2', name: 'Business Value', token: 'BV' },
      { id: 'js-2', name: 'Job Size', token: 'JS' },
    ],
    outputs: [
      { name: 'Score', token: 'S', formula: 'BV / JS', isPrimary: true },
    ],
  },
  projects: [
    {
      projectId: 'stale',
      scoringModelVersion: 1,
      needsRescore: true,
      ratings: [
        { criterionId: 'bv-1', criterionToken: 'BV', ratingValue: 8, order: 1 },
        { criterionId: 'js-1', criterionToken: 'JS', ratingValue: 2, order: 2 },
      ],
      outputs: [
        { token: 'S', name: 'Score', value: 4, isPrimary: true, order: 1 },
      ],
    },
    {
      projectId: 'fresh',
      scoringModelVersion: 2,
      needsRescore: false,
      ratings: [
        { criterionId: 'bv-2', criterionToken: 'BV', ratingValue: 5, order: 1 },
        { criterionId: 'js-2', criterionToken: 'JS', ratingValue: 1, order: 2 },
      ],
      outputs: [
        { token: 'S', name: 'Score', value: 5, isPrimary: true, order: 1 },
      ],
    },
  ],
} as unknown as PortfolioRankingScoreboardDto

const renderBoard = () => {
  render(
    <ProjectRankingBoard
      portfolioId="portfolio"
      portfolioKey={1}
      projects={[stale, fresh]}
      scoreboard={scoreboard}
      canManage={false}
      refetch={vi.fn()}
      refetchScoreboard={vi.fn()}
    />,
  )
  const { columns } = mockGrid.mock.lastCall![0] as {
    columns: (context: GridColumnContext) => Column[]
  }
  return columns({ isDragEnabled: false } as GridColumnContext)
}

const column = (columns: Column[], id: string) =>
  columns.find((c) => c.id === id)!

describe('ProjectRankingBoard', () => {
  beforeEach(() => mockGrid.mockClear())

  it('places an earlier version score under the current columns by token', () => {
    // Arrange & Act
    const columns = renderBoard()

    // Assert
    expect(column(columns, 'criterion:BV').accessorFn!(stale)).toBe(8)
    expect(column(columns, 'criterion:JS').accessorFn!(stale)).toBe(2)
    expect(column(columns, 'criterion:BV').accessorFn!(fresh)).toBe(5)
  })

  it('flags a score from an earlier version for a re-score', async () => {
    // Arrange
    const user = userEvent.setup()
    const score = column(renderBoard(), 'output:S')

    // Act
    render(score.cell!({ row: { original: stale }, getValue: () => 4 }))
    await user.hover(screen.getByText('4.00'))

    // Assert
    expect(
      await screen.findByText(
        'Scored with version 1 of the scoring model; re-score it to compare with the current version.',
      ),
    ).toBeInTheDocument()
  })

  it('flags an earlier version score that has no value under the current primary token', async () => {
    // Arrange
    const user = userEvent.setup()
    const score = column(renderBoard(), 'output:S')

    // Act
    render(score.cell!({ row: { original: stale }, getValue: () => null }))
    await user.hover(screen.getByText('Needs re-score'))

    // Assert
    expect(screen.queryByText('Unscored')).not.toBeInTheDocument()
    expect(
      await screen.findByText(
        'Scored with version 1 of the scoring model; re-score it to compare with the current version.',
      ),
    ).toBeInTheDocument()
  })

  it('shows a project with no score as unscored', () => {
    // Arrange
    const score = column(renderBoard(), 'output:S')
    const unscored = project('unscored', 'Unscored Project')

    // Act
    render(score.cell!({ row: { original: unscored }, getValue: () => null }))

    // Assert
    expect(screen.getByText('Unscored')).toBeInTheDocument()
  })

  it('does not flag a score from the current version', async () => {
    // Arrange
    const user = userEvent.setup()
    const score = column(renderBoard(), 'output:S')

    // Act
    render(score.cell!({ row: { original: fresh }, getValue: () => 5 }))
    await user.hover(screen.getByText('5.00'))

    // Assert
    expect(screen.queryByText(/Scored with version/)).not.toBeInTheDocument()
  })
})
