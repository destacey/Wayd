import { render, screen } from '@testing-library/react'
import { userEvent } from '@testing-library/user-event'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { asCalendarDate } from '@/src/utils/calendar-date'
import ProjectsCardView from './projects-card-view'
import { ProjectListDto } from '@/src/services/api/wayd.schemas'

vi.mock('antd', async (importOriginal) => ({
  ...(await importOriginal<typeof import('antd')>()),
  Card: ({ children, onClick }: any) => <div onClick={onClick}>{children}</div>,
  Flex: ({ children }: any) => <div>{children}</div>,
  Segmented: ({ value, onChange, options }: any) => (
    <div>
      {options.map((option: any) => (
        <button
          key={option.value}
          type="button"
          aria-pressed={value === option.value}
          onClick={() => onChange(option.value)}
        >
          {option.label}
        </button>
      ))}
    </div>
  ),
  Spin: () => <div data-testid="spin" />,
  Typography: {
    Text: ({ children }: any) => <span>{children}</span>,
  },
}))

vi.mock('@/src/components/common', () => ({
  LifecycleStatusTag: () => <span>Status</span>,
}))

vi.mock('@/src/components/common/planning/timeline-progress', () => {
  const MockTimelineProgress = ({ dateFormat }: { dateFormat: string }) => (
    <div data-testid="timeline-progress">{dateFormat}</div>
  )
  MockTimelineProgress.displayName = 'MockTimelineProgress'
  return { default: MockTimelineProgress }
})

vi.mock('./stage-timeline', () => {
  const MockStageTimeline = () => <div data-testid="stage-timeline" />
  MockStageTimeline.displayName = 'MockStageTimeline'
  return { default: MockStageTimeline }
})

vi.mock('../projects/_components', () => ({
  ProjectHealthCheckTag: () => null,
}))

function createProject(
  overrides: Partial<ProjectListDto> & { key: string; name: string },
): ProjectListDto {
  const { key, name, ...rest } = overrides

  return {
    id: key,
    key,
    name,
    status: { id: 1, name: 'Active' } as any,
    portfolio: { id: 'portfolio-1', key: 1, name: 'Portfolio' } as any,
    projectSponsors: [],
    projectOwners: [],
    projectManagers: [],
    projectMembers: [],
    strategicThemes: [],
    stages: [],
    rank: 0,
    canManageProject: true,
    ...rest,
  } as ProjectListDto
}

function getProjectLinkNames() {
  return screen.getAllByRole('link').map((link) => link.textContent)
}

describe('ProjectsCardView', () => {
  const projects = [
    createProject({ key: 'BETA', name: 'Beta Project', position: 2 }),
    createProject({ key: 'ALPHA', name: 'Alpha Project', position: 3 }),
    createProject({ key: 'GAMMA', name: 'Gamma Project', position: 1 }),
  ]

  it('sorts projects by name by default', () => {
    render(
      <ProjectsCardView
        projects={projects}
        isLoading={false}
        onCardClick={vi.fn()}
      />,
    )

    expect(getProjectLinkNames()).toEqual([
      'Alpha Project',
      'Beta Project',
      'Gamma Project',
    ])
  })

  it('adds the year to the dates once midnight passes into the next one', () => {
    // Arrange
    startJustBeforeMidnight(2026, 12, 31)
    render(
      <ProjectsCardView
        projects={[
          createProject({
            key: 'ALPHA',
            name: 'Alpha Project',
            start: asCalendarDate('2026-01-05'),
            end: asCalendarDate('2027-03-31'),
          }),
        ]}
        isLoading={false}
        onCardClick={vi.fn()}
      />,
    )
    const before = screen.getByTestId('timeline-progress').textContent

    // Act
    passMidnight()

    // Assert
    expect(before).toBe('MMM D')
    expect(screen.getByTestId('timeline-progress')).toHaveTextContent(
      'MMM D, YYYY',
    )
  })

  it('sorts projects by rank when selected', async () => {
    render(
      <ProjectsCardView
        projects={projects}
        isLoading={false}
        onCardClick={vi.fn()}
      />,
    )

    await userEvent.click(screen.getByText('by rank'))

    expect(getProjectLinkNames()).toEqual([
      'Gamma Project',
      'Beta Project',
      'Alpha Project',
    ])
  })
})
