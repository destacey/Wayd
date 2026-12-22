import type { Mock } from 'vitest'
import React from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Grid } from 'antd'
import RecordLayout from './record-layout'

const mockReplace = vi.fn()
let mockParams = new URLSearchParams()

vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace: mockReplace }),
  usePathname: () => '/organizations/teams/14',
  useSearchParams: () => mockParams,
}))

vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    Grid: { ...actual.Grid, useBreakpoint: vi.fn() },
  }
})

const mockBreakpoint = Grid.useBreakpoint as unknown as Mock

const SECTIONS = [
  { id: 'overview', label: 'Overview' },
  { id: 'backlog', label: 'Backlog', count: 42 },
]
const REPORTS = [{ id: 'cycle-time', label: 'Cycle Time' }]

const renderLayout = (
  props?: Partial<React.ComponentProps<typeof RecordLayout>>,
) =>
  render(
    <RecordLayout
      sections={SECTIONS}
      reports={REPORTS}
      defaultSection="overview"
      {...props}
    >
      {(section) => <div>section: {section}</div>}
    </RecordLayout>,
  )

describe('RecordLayout', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockParams = new URLSearchParams()
    mockBreakpoint.mockReturnValue({ md: true, lg: true })
  })

  it('renders the default section when the URL carries no param', () => {
    // Arrange / Act
    renderLayout()

    // Assert
    expect(screen.getByText('section: overview')).toBeInTheDocument()
  })

  it('renders the section named in the URL', () => {
    // Arrange
    mockParams = new URLSearchParams('section=backlog')

    // Act
    renderLayout()

    // Assert
    expect(screen.getByText('section: backlog')).toBeInTheDocument()
  })

  it('falls back to the default when the URL names an unknown section', () => {
    // Arrange — a shared link can reach someone without access to that section
    mockParams = new URLSearchParams('section=nope')

    // Act
    renderLayout()

    // Assert
    expect(screen.getByText('section: overview')).toBeInTheDocument()
  })

  it('writes a bare URL for the default section', async () => {
    // Arrange
    mockParams = new URLSearchParams('section=backlog')
    renderLayout()

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Overview/ }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith('/organizations/teams/14', {
      scroll: false,
    })
  })

  it('writes a section param for any other section, without scrolling', async () => {
    // Arrange
    renderLayout()

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Backlog/ }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/teams/14?section=backlog',
      { scroll: false },
    )
  })

  it('keeps other query state when changing section', async () => {
    // Arrange — a filter the page holds in the URL alongside the section.
    mockParams = new URLSearchParams('programStatus=2,1')
    renderLayout()

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Backlog/ }))

    // Assert — rebuilding the URL from the section alone would drop the
    // filter, resetting it to its default on every section change.
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/teams/14?programStatus=2%2C1&section=backlog',
      { scroll: false },
    )
  })

  it('keeps other query state when returning to the default section', async () => {
    // Arrange
    mockParams = new URLSearchParams('section=backlog&programStatus=2,1')
    renderLayout()

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Overview/ }))

    // Assert — the section param goes, the filter stays.
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/teams/14?programStatus=2%2C1',
      { scroll: false },
    )
  })

  it('drops the start parameters when leaving the section they opened', async () => {
    // Arrange
    mockParams = new URLSearchParams(
      'section=cycle-time&from=2026-01-01&programStatus=2',
    )
    renderLayout({ startParams: ['from', 'window'] })

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Backlog/ }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/teams/14?section=backlog&programStatus=2',
      { scroll: false },
    )
  })

  it('drops the start parameters when returning to the default section', async () => {
    // Arrange
    mockParams = new URLSearchParams('section=backlog&window=5')
    renderLayout({ startParams: ['window'] })

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Overview/ }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith('/organizations/teams/14', {
      scroll: false,
    })
  })

  it('keeps the start parameters when the active section is chosen again', async () => {
    // Arrange
    mockParams = new URLSearchParams('section=backlog&window=5')
    renderLayout({ startParams: ['window'] })

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Backlog/ }))

    // Assert
    expect(mockReplace).not.toHaveBeenCalledWith(
      '/organizations/teams/14?section=backlog',
      expect.anything(),
    )
  })

  it('addresses reports the same way as sections', async () => {
    // Arrange
    renderLayout()

    // Act
    await userEvent.click(screen.getByRole('tab', { name: /Cycle Time/ }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/teams/14?section=cycle-time',
      { scroll: false },
    )
  })

  it('heads the content with the active section label', () => {
    // Arrange
    mockParams = new URLSearchParams('section=backlog')

    // Act
    renderLayout()

    // Assert — the rail marks position; the content needs its own heading, or
    // a section opens as an unlabelled grid under the identity bar.
    expect(screen.getByRole('heading', { name: 'Backlog' })).toBeInTheDocument()
  })

  it('places section actions beside that heading', () => {
    // Arrange / Act
    render(
      <RecordLayout
        sections={SECTIONS}
        defaultSection="overview"
        sectionActions={<button>Add item</button>}
      >
        {() => <div>content</div>}
      </RecordLayout>,
    )

    // Assert
    expect(screen.getByRole('button', { name: 'Add item' })).toBeInTheDocument()
  })

  it('omits the heading for a section that renders its own', () => {
    // Arrange — the cycle time report titles itself alongside its controls, so
    // the layout heading would stack a duplicate above it.
    mockParams = new URLSearchParams('section=cycle-time')

    // Act
    render(
      <RecordLayout
        sections={SECTIONS}
        reports={[{ id: 'cycle-time', label: 'Cycle Time', hideHeading: true }]}
        defaultSection="overview"
      >
        {() => <div>report content</div>}
      </RecordLayout>,
    )

    // Assert — still reachable in the rail, just not repeated in the content
    expect(screen.queryByRole('heading', { name: 'Cycle Time' })).toBeNull()
    expect(screen.getByRole('tab', { name: /Cycle Time/ })).toBeInTheDocument()
  })

  it('shows counts in the rail', () => {
    // Arrange / Act
    renderLayout()

    // Assert
    expect(screen.getByText('42')).toBeInTheDocument()
  })

  it('renders a Select instead of the rail below the md breakpoint', () => {
    // Arrange
    mockBreakpoint.mockReturnValue({ md: false })

    // Act
    renderLayout()

    // Assert
    expect(screen.queryByRole('tablist')).toBeNull()
    expect(screen.getByRole('combobox')).toBeInTheDocument()
  })

  it('mounts the section once while the breakpoints are first measured', () => {
    // Arrange — useBreakpoint reports nothing on the first render
    mockBreakpoint.mockReturnValue({})
    const mounted = vi.fn()
    const Section = () => {
      React.useEffect(() => {
        mounted()
      }, [])
      return <div>section body</div>
    }
    const layout = () => (
      <RecordLayout
        sections={SECTIONS}
        reports={REPORTS}
        defaultSection="overview"
      >
        {() => <Section />}
      </RecordLayout>
    )
    const { rerender } = render(layout())

    // Act
    mockBreakpoint.mockReturnValue({ md: true, lg: true })
    rerender(layout())

    // Assert
    expect(screen.getByText('section body')).toBeInTheDocument()
    expect(mounted).toHaveBeenCalledTimes(1)
  })

  it('keeps the rail usable when a section throws', () => {
    // Arrange
    const Boom = () => {
      throw new Error('section blew up')
    }
    const spy = vi.spyOn(console, 'error').mockImplementation(() => {})

    // Act
    render(
      <RecordLayout sections={SECTIONS} defaultSection="overview">
        {() => <Boom />}
      </RecordLayout>,
    )

    // Assert — the failure is contained; navigation survives
    expect(
      screen.getByText('This section could not be loaded'),
    ).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: /Backlog/ })).toBeInTheDocument()

    spy.mockRestore()
  })
})

describe('RecordLayout with a single section', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockParams = new URLSearchParams()
    mockBreakpoint.mockReturnValue({ md: true, lg: true, xl: true })
  })

  const ONE = [{ id: 'narrative', label: 'Risk' }]

  const renderOne = () =>
    render(
      <RecordLayout sections={ONE} defaultSection="narrative">
        {(section) => <div>section: {section}</div>}
      </RecordLayout>,
    )

  it('renders no rail, which would only say there is nowhere to go', () => {
    // Arrange / Act
    renderOne()

    // Assert
    expect(screen.queryByRole('tablist')).toBeNull()
    expect(screen.getByText('section: narrative')).toBeInTheDocument()
  })

  it('drops the heading, which would only echo the identity bar', () => {
    // Arrange / Act
    renderOne()

    // Assert
    expect(screen.queryByRole('heading', { name: 'Risk' })).toBeNull()
  })

  it('keeps the heading when the section has actions to place', () => {
    // Arrange / Act — the actions need a row, and a bare row of buttons
    // reads as detached.
    render(
      <RecordLayout
        sections={ONE}
        defaultSection="narrative"
        sectionActions={<button>Add check</button>}
      >
        {() => <div>content</div>}
      </RecordLayout>,
    )

    // Assert
    expect(screen.getByRole('heading', { name: 'Risk' })).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Add check' }),
    ).toBeInTheDocument()
  })

  it('still shows a rail once a report joins the single section', () => {
    // Arrange / Act — reports count toward the rail, so a record with one
    // section and one report can still be navigated.
    render(
      <RecordLayout
        sections={ONE}
        reports={[{ id: 'health', label: 'Health Report' }]}
        defaultSection="narrative"
      >
        {() => <div>content</div>}
      </RecordLayout>,
    )

    // Assert
    expect(screen.getByRole('tablist')).toBeInTheDocument()
  })
})

describe('RecordLayout record facts', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockParams = new URLSearchParams()
  })

  const FACTS = <div>fact: code PLAT</div>

  it('renders no facts panel when the page passes none', () => {
    // Arrange
    mockBreakpoint.mockReturnValue({ md: true, lg: true, xl: true })

    // Act
    renderLayout()

    // Assert
    expect(screen.queryByRole('complementary')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Details/ })).toBeNull()
  })

  it('keeps the panel closed until asked for, so content keeps the width', () => {
    // Arrange
    mockBreakpoint.mockReturnValue({ md: true, lg: true, xl: true })

    // Act
    renderLayout({ facts: FACTS })

    // Assert
    expect(screen.queryByText('fact: code PLAT')).not.toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Show Details panel' }),
    ).toBeInTheDocument()
  })

  it('opens the panel beside the content from the edge handle', async () => {
    // Arrange
    const user = userEvent.setup()
    mockBreakpoint.mockReturnValue({ md: true, lg: true, xl: true })
    renderLayout({ facts: FACTS })

    // Act
    await user.click(screen.getByRole('button', { name: 'Show Details panel' }))

    // Assert — a real column in the row, not an overlay
    expect(screen.getByText('fact: code PLAT')).toBeInTheDocument()
    expect(
      screen.getByRole('complementary', { name: 'Details' }),
    ).toBeInTheDocument()
  })

  it('closes the panel again from inside it', async () => {
    // Arrange
    const user = userEvent.setup()
    mockBreakpoint.mockReturnValue({ md: true, lg: true, xl: true })
    renderLayout({ facts: FACTS })
    await user.click(screen.getByRole('button', { name: 'Show Details panel' }))

    // Act
    await user.click(screen.getByRole('button', { name: 'Hide Details panel' }))

    // Assert
    expect(screen.queryByText('fact: code PLAT')).not.toBeInTheDocument()
  })

  it('puts the facts after the section content on mobile', () => {
    // Arrange — a long facts block between the nav and the section would push
    // the content off screen.
    mockBreakpoint.mockReturnValue({})

    // Act
    const { container } = renderLayout({ facts: FACTS })

    // Assert
    const text = container.textContent ?? ''
    expect(text.indexOf('section: overview')).toBeLessThan(
      text.indexOf('fact: code PLAT'),
    )
  })

  it('renders the facts inline below md, not behind a control', () => {
    // Arrange — nothing is dropped on mobile, it only moves.
    mockBreakpoint.mockReturnValue({})

    // Act
    renderLayout({ facts: FACTS })

    // Assert
    expect(screen.getByText('fact: code PLAT')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Details/ }),
    ).not.toBeInTheDocument()
  })
})
