import { render, screen } from '@testing-library/react'
import { ScoringModelDetailsDto } from '@/src/services/api/wayd.schemas'
import ScoringModelFacts from './scoring-model-facts'

const scoringModel = (
  overrides: Partial<ScoringModelDetailsDto> = {},
): ScoringModelDetailsDto =>
  ({
    id: 'c8d3e100-0000-0000-0000-000000000001',
    key: 1,
    name: 'WSJF',
    description: 'Weighted shortest job first',
    state: { id: 2, name: 'Active' },
    versionId: 'c8d3e100-0000-0000-0000-000000000002',
    version: 2,
    versionState: { id: 2, name: 'Active' },
    changeNote: null,
    criteria: [],
    scales: [],
    outputs: [],
    ...overrides,
  }) as ScoringModelDetailsDto

/** The value rendered under a given label. */
const valueFor = (label: string) =>
  screen.getByText(label).parentElement?.textContent?.replace(label, '')

describe('ScoringModelFacts', () => {
  it('renders the record facts', () => {
    // Arrange / Act
    render(<ScoringModelFacts scoringModel={scoringModel()} />)

    // Assert
    expect(valueFor('Key')).toBe('1')
    expect(valueFor('State')).toBe('Active')
    expect(valueFor('Description')).toBe('Weighted shortest job first')
  })

  it('omits an empty description', () => {
    // Arrange / Act
    render(
      <ScoringModelFacts scoringModel={scoringModel({ description: '' })} />,
    )

    // Assert
    expect(screen.queryByText('Description')).not.toBeInTheDocument()
  })

  it('names the version on show and its state as people say it', () => {
    // Arrange / Act
    render(
      <ScoringModelFacts
        scoringModel={scoringModel({
          version: 3,
          versionState: { id: 1, name: 'Proposed' },
          changeNote: 'Added Strategic Fit',
        })}
      />,
    )

    // Assert
    expect(valueFor('Version')).toBe('3 · Draft')
    expect(valueFor('Change Note')).toBe('Added Strategic Fit')
  })

  it('omits an empty change note', () => {
    // Arrange / Act
    render(<ScoringModelFacts scoringModel={scoringModel()} />)

    // Assert
    expect(valueFor('Version')).toBe('2 · Current')
    expect(screen.queryByText('Change Note')).not.toBeInTheDocument()
  })

  it('tolerates a model with no state', () => {
    // Arrange / Act — state is required on the DTO, but the facts must render
    // without it.
    render(
      <ScoringModelFacts
        scoringModel={scoringModel({ state: undefined as any })}
      />,
    )

    // Assert
    expect(screen.getByText('State')).toBeInTheDocument()
  })
})
