import { render, screen, fireEvent, within } from '@testing-library/react'
import SettingsMenu from './settings-menu'

const mockHasClaim = vi.fn()
/** Flag name → enabled. The rail reads more than one flag, so the mock keys on
 *  the name rather than answering the same for all of them. */
const mockFlags: Record<string, boolean> = {}

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasClaim: mockHasClaim }),
}))

// Keyed by flag: the rail gates two groups on two different flags, so a single shared return value
// would tie them together and let one group's test silently decide the other's.
vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    useFeatureFlag: (name: string) => ({
      isEnabled: mockFlags[name] ?? false,
      isLoading: false,
    }),
  }
})

// Imports is not gated on a claim — it appears when the viewer has at least one import type they may
// see, which is the same condition under which the page has anything on it.
let mockImportDefinitions: { key: string }[] = []

vi.mock('@/src/store/features/admin/imports-api', () => ({
  useGetImportDefinitionsQuery: () => ({ data: mockImportDefinitions }),
}))

// Workflow Schemes appears only once some owner type has record types to send to workflows.
let mockOwnerTypes: { key: string; hasRecordTypes: boolean }[] = []

vi.mock('@/src/store/features/common/status-workflows-api', () => ({
  useGetWorkflowOwnerTypesQuery: () => ({ data: mockOwnerTypes }),
}))

vi.mock('next/navigation', () => ({
  usePathname: () => '/settings/user-management/users',
}))

const renderMenu = () => render(<SettingsMenu />)

/** The visible group headings, in rail order. */
const groups = () =>
  Array.from(document.querySelectorAll('.ant-menu-item-group-title')).map(
    (el) => el.textContent?.trim(),
  )

/** The labels of the items under the group headed `title`. */
const itemsIn = (title: string) => {
  const group = Array.from(
    document.querySelectorAll('.ant-menu-item-group'),
  ).find(
    (el) =>
      el.querySelector('.ant-menu-item-group-title')?.textContent?.trim() ===
      title,
  )
  return Array.from(group?.querySelectorAll('.ant-menu-item') ?? []).map((el) =>
    el.textContent?.trim(),
  )
}

const allowAll = () => mockHasClaim.mockReturnValue(true)
const withImportTypes = (...keys: string[]) => {
  mockImportDefinitions = keys.map((key) => ({ key }))
}
const allowOnly = (...granted: string[]) =>
  mockHasClaim.mockImplementation((_type: string, value: string) =>
    granted.includes(value),
  )

/** The rail's groups when nothing is filtered or gated. */
const allGroups = [
  'Access',
  'Organization',
  'Planning',
  'Product Management',
  'PPM',
  'Work Management',
  'System',
]

describe('SettingsMenu', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    allowAll()
    mockFlags['planning-poker'] = true
    mockFlags['product-management'] = true
    withImportTypes('employees')
    mockOwnerTypes = []
  })

  describe('grouping', () => {
    it('renders the groups in order', () => {
      // Arrange / Act — most-visited first, System last
      renderMenu()

      // Assert
      expect(groups()).toEqual(allGroups)
    })

    it('hides Product Management, and the product tags in it, when the flag is off', () => {
      // Arrange — the whole area is unreachable behind the flag, so a heading over an unopenable
      // page would be worse than no heading.
      mockFlags['product-management'] = false

      // Act
      renderMenu()

      // Assert
      expect(groups()).not.toContain('Product Management')
      expect(screen.queryByText('Product Tags')).not.toBeInTheDocument()
    })

    it.each([
      ['Permissions.AccessElevations.View', 'Admin Access'],
      ['Permissions.Users.View', 'Users'],
    ])('offers a holder of %s alone only %s under Access', (permission, item) => {
      // Arrange
      allowOnly(permission)

      // Act
      renderMenu()

      // Assert
      expect(itemsIn('Access')).toEqual([item])
    })

    it.each([
      ['a manager', ['View', 'Manage'], true, true],
      ['someone who may only view the tree', ['View'], true, false],
      ['a manager who may not view the tree', ['Manage'], true, false],
      ['a manager while the feature is off', ['View', 'Manage'], false, false],
    ])(
      'offers the business organization types to %s: %s',
      (_, actions, flag, offered) => {
        // Arrange
        mockFlags['business-organizations'] = flag
        allowOnly(
          ...actions.map((a) => `Permissions.BusinessOrganizations.${a}`),
        )

        // Act
        renderMenu()

        // Assert
        expect(screen.queryAllByText('Business Organization Types')).toHaveLength(
          offered ? 1 : 0,
        )
      },
    )

    it('does not offer environments, which live in the Product Management area', () => {
      // Arrange — an environment is a record with an activity trail, a deployment count and a
      // retire lifecycle, not a setting, so it sits with the rest of delivery.
      // Act
      renderMenu()

      // Assert
      expect(screen.queryByText('Environments')).not.toBeInTheDocument()
    })

    it('puts scoring models under PPM', () => {
      // Arrange — a scoring model exists to rank projects, so it belongs with
      // the other PPM configuration rather than in a group of its own.
      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Scoring Models')).toBeInTheDocument()
    })

    it('puts connections under System', () => {
      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Connections')).toBeInTheDocument()
    })

    it('puts the general settings under System', () => {
      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('General')).toBeInTheDocument()
    })

    it('puts the scheduling settings under System', () => {
      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Scheduling')).toBeInTheDocument()
    })

    it('puts the sprint metrics settings under Work Management', () => {
      // Arrange — System holds only what is global to the platform; the
      // sprint window is about how teams' sprints are measured.
      // Act
      renderMenu()

      // Assert
      expect(itemsIn('Work Management')).toContain('Sprint Metrics')
      expect(itemsIn('System')).not.toContain('Sprint Metrics')
    })

    it('puts the team metric defaults under Organization', () => {
      // Arrange — the default sets are what teams show, so they sit with
      // the rest of the team configuration rather than under System.
      // Act
      renderMenu()

      // Assert
      expect(itemsIn('Organization')).toContain('Team Metrics')
      expect(itemsIn('System')).not.toContain('Team Metrics')
    })

    it('puts KPI categories under System when KPIs are on', () => {
      // Arrange — every area's scorecards share the categories.
      mockFlags.kpis = true

      // Act
      renderMenu()

      // Assert
      expect(itemsIn('System')).toContain('KPI Categories')
      expect(itemsIn('Organization')).not.toContain('KPI Categories')
    })

    it('hides Planning when the planning poker flag is off', () => {
      // Arrange — the group holds only estimation scales, so the flag takes
      // the whole group with it.
      mockFlags['planning-poker'] = false

      // Act
      renderMenu()

      // Assert
      expect(groups()).not.toContain('Planning')
    })

    it('hides Product Management when its flag is off', () => {
      // Arrange — the group holds only product tags, so the flag takes the
      // whole group with it.
      mockFlags['product-management'] = false

      // Act
      renderMenu()

      // Assert
      expect(groups()).not.toContain('Product Management')
    })

    it('drops a group the viewer can see nothing in', () => {
      // Arrange — a heading over nothing is worse than no heading. Work
      // Management carries no View permission, so it always survives. Imports
      // is not claim-gated either, so it has to be emptied to leave System bare.
      allowOnly('Permissions.Users.View')
      withImportTypes()

      // Act
      renderMenu()

      // Assert
      expect(groups()).toEqual(['Access', 'Work Management'])
    })

    it('renders groups as headings, not collapsible submenus', () => {
      // Arrange / Act — every item stays one click away. Fifteen items fit a
      // viewport, and collapsing would cost a click on each move between
      // groups, which is the common way people work in settings.
      renderMenu()

      // Assert
      expect(document.querySelector('.ant-menu-submenu')).toBeNull()
      expect(screen.getByText('Scoring Models')).toBeInTheDocument()
      expect(screen.getByText('Messaging')).toBeInTheDocument()
    })

    it('keeps a group when the viewer can see only one of its items', () => {
      // Arrange
      allowOnly('Permissions.ScoringModels.View')

      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Scoring Models')).toBeInTheDocument()
      expect(
        screen.queryByText('Expenditure Categories'),
      ).not.toBeInTheDocument()
    })
  })

  describe('imports', () => {
    it('shows Imports when the viewer has an import type to see', () => {
      // Arrange
      withImportTypes('employees')

      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Imports')).toBeInTheDocument()
    })

    it('hides Imports when there is no import type the viewer may see', () => {
      // Arrange — no claim gates this entry, so an empty list is the only thing that can hide it
      withImportTypes()

      // Act
      renderMenu()

      // Assert
      expect(screen.queryByText('Imports')).not.toBeInTheDocument()
    })

    it('shows Imports even to a viewer with no other System permission', () => {
      // Arrange — being allowed to submit a file is what entitles you to see how it went, and that
      // is not one of the claims this rail knows about
      allowOnly()
      withImportTypes('employees')

      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Imports')).toBeInTheDocument()
    })
  })

  describe('workflow schemes', () => {
    it('shows Workflow Schemes once an owner type has record types', () => {
      // Arrange
      mockOwnerTypes = [
        { key: 'product.product', hasRecordTypes: false },
        { key: 'work.item', hasRecordTypes: true },
      ]

      // Act
      renderMenu()

      // Assert
      expect(screen.getByText('Workflow Schemes')).toBeInTheDocument()
    })

    it('hides Workflow Schemes while no owner type has record types', () => {
      // Arrange
      mockOwnerTypes = [{ key: 'product.product', hasRecordTypes: false }]

      // Act
      renderMenu()

      // Assert
      expect(screen.queryByText('Workflow Schemes')).not.toBeInTheDocument()
      expect(screen.getByText('Status Workflows')).toBeInTheDocument()
    })
  })

  describe('filtering', () => {
    it('narrows to the matching item', () => {
      // Arrange
      renderMenu()

      // Act
      fireEvent.change(screen.getByLabelText('Find a setting'), {
        target: { value: 'scoring' },
      })

      // Assert — only PPM survives, and only its matching child
      expect(groups()).toEqual(['PPM'])
      expect(screen.getByText('Scoring Models')).toBeInTheDocument()
      expect(screen.queryByText('Project Lifecycles')).not.toBeInTheDocument()
    })

    it('matches a group by its own name and keeps its items', () => {
      // Arrange
      renderMenu()

      // Act
      fireEvent.change(screen.getByLabelText('Find a setting'), {
        target: { value: 'access' },
      })

      // Assert
      expect(groups()).toEqual(['Access'])
      expect(screen.getByText('Users')).toBeInTheDocument()
      expect(screen.getByText('Roles')).toBeInTheDocument()
    })

    it('is case insensitive', () => {
      // Arrange
      renderMenu()

      // Act
      fireEvent.change(screen.getByLabelText('Find a setting'), {
        target: { value: 'MESSAGING' },
      })

      // Assert
      expect(groups()).toEqual(['System'])
    })

    it('says so when nothing matches', () => {
      // Arrange — an empty rail with no explanation reads as a broken menu
      renderMenu()

      // Act
      fireEvent.change(screen.getByLabelText('Find a setting'), {
        target: { value: 'zzzz' },
      })

      // Assert
      expect(groups()).toEqual([])
      expect(screen.getByText(/No settings match/)).toBeInTheDocument()
    })

    it('restores the full menu when the query is cleared', () => {
      // Arrange
      renderMenu()
      const input = screen.getByLabelText('Find a setting')
      fireEvent.change(input, { target: { value: 'scoring' } })

      // Act
      fireEvent.change(input, { target: { value: '' } })

      // Assert
      // Every group is back, so compare against the unfiltered rail rather
      // than a literal count that goes stale each time a group is added.
      expect(groups()).toEqual(allGroups)
    })
  })

  describe('current page', () => {
    it('marks the item for the current route', () => {
      // Arrange / Act — the mocked pathname is the users list
      renderMenu()

      // Assert
      const selected = document.querySelector('.ant-menu-item-selected')
      expect(selected).not.toBeNull()
      expect(
        within(selected as HTMLElement).getByText('Users'),
      ).toBeInTheDocument()
    })
  })
})
