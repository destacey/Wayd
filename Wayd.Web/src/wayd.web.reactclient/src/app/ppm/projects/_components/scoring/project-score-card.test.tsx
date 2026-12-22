import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ScoreSummaryDto } from '@/src/services/api/wayd.schemas'
import { asInstant } from '@/src/utils/instant'
import ProjectScoreCard from './project-score-card'

vi.mock('@/src/store/features/ppm/project-scores-api', () => ({
  useGetProjectScoringContextQuery: () => ({
    data: undefined,
    isFetching: false,
  }),
}))

vi.mock('./project-score-history-drawer', () => ({ default: () => null }))

const score = (overrides: Partial<ScoreSummaryDto> = {}): ScoreSummaryDto => ({
  value: 4,
  scoredOn: asInstant('2026-12-01T09:00:00Z'),
  scoringModelId: 'version-1',
  scoringModelName: 'WSJF',
  scoringModelVersion: 1,
  needsRescore: false,
  ...overrides,
})

const renderCard = (currentScore: ScoreSummaryDto) =>
  render(
    <ProjectScoreCard
      projectId="project"
      scoringModel={{ id: 'model', key: 1, name: 'WSJF' }}
      currentScore={currentScore}
      canManageProject={false}
    />,
  )

describe('ProjectScoreCard', () => {
  it('names the version the score was taken with', () => {
    // Arrange / Act
    renderCard(score())

    // Assert
    expect(screen.getByText(/WSJF v1/)).toBeInTheDocument()
    expect(screen.queryByText('Needs re-score')).not.toBeInTheDocument()
  })

  it('flags a score from an earlier version for a re-score', async () => {
    // Arrange
    const user = userEvent.setup()
    renderCard(score({ needsRescore: true }))

    // Act
    await user.hover(screen.getByText('Needs re-score'))

    // Assert
    expect(
      await screen.findByText(
        'Scored with version 1 of the scoring model; re-score it to compare with projects scored on the current version.',
      ),
    ).toBeInTheDocument()
  })

  it("flags a score from another model for a re-score with the portfolio's", async () => {
    // Arrange
    const user = userEvent.setup()
    renderCard(score({ scoringModelVersion: null, needsRescore: true }))

    // Act
    await user.tab()

    // Assert
    expect(screen.getByText('Needs re-score')).toHaveFocus()
    expect(
      await screen.findByText(
        "Scored with a scoring model other than the portfolio's; re-score it to rank it with the portfolio's projects.",
      ),
    ).toBeInTheDocument()
  })
})
