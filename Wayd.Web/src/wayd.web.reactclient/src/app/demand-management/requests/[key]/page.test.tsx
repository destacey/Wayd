import React, { Suspense } from 'react'
import { act, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import IntakeRequestDetailsPage from './page'

let mockSearchParams = new URLSearchParams()
const mockReplace = vi.fn()
const mockRouter = { replace: mockReplace, push: vi.fn() }

vi.mock('next/navigation', () => ({
  notFound: vi.fn(),
  usePathname: () => '/demand-management/requests/42',
  useRouter: () => mockRouter,
  useSearchParams: () => mockSearchParams,
}))

// jsdom has no matchMedia; pin a wide viewport so the rail renders.
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    Grid: {
      ...actual.Grid,
      useBreakpoint: () => ({ md: true, lg: true, xl: true }),
    },
  }
})

// The markdown renderer and editor have their own suites; plain stand-ins keep this one on the form.
vi.mock('@/src/components/common/markdown', () => ({
  MarkdownRenderer: ({ markdown }: { markdown: string }) => (
    <div data-testid="markdown">{markdown}</div>
  ),
  MarkdownEditor: () => <textarea data-testid="markdown-editor" />,
}))

// The record header renders the follow eye itself.
vi.mock('@/src/components/common/follow-button', () => ({
  default: ({ ownerType, ownerId }: { ownerType: string; ownerId: string }) => (
    <button
      type="button"
      data-testid="follow"
      data-owner={`${ownerType}:${ownerId}`}
    >
      Follow
    </button>
  ),
}))

vi.mock('@/src/components/common', () => ({
  PageActions: ({ actionItems }: { actionItems: any[] }) => (
    <div data-testid="page-actions">
      {actionItems.map((item) => (
        <button
          key={item.key}
          type="button"
          disabled={item.disabled}
          onClick={item.onClick}
        >
          {item.label}
        </button>
      ))}
    </div>
  ),
}))

// The real auth context imports the hooks barrel back, which the barrel's mock below cannot survive.
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasClaim: vi.fn(() => true),
    hasPermissionClaim: vi.fn(() => true),
  }),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: vi.fn(), success: vi.fn() }),
}))

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

vi.mock('@/src/components/hoc', () => ({
  authorizePage: (Component: React.ComponentType<any>) => Component,
  requireFeatureFlag: (Component: React.ComponentType<any>) => Component,
}))

const summary = {
  id: 'r-42',
  key: 42,
  title: 'Rotate the VPN certificates',
  desk: { id: 'd-1', key: 1, name: 'IT' },
  requester: { id: 'e-1', key: 1, name: 'Avery Example' },
  channel: { id: 'c-1', name: 'Security' },
  status: { id: 's-1', name: 'Submitted', category: 'Proposed', alias: 1 },
  tags: [
    { id: 't-1', name: 'Payments', categoryId: 'a-1', categoryName: 'Area' },
  ],
}

const substance = {
  description: 'The certificates expire in March.',
  submittedBy: { id: 'e-1', key: 1, name: 'Avery Example' },
  participants: [
    {
      employee: { id: 'e-2', key: 2, name: 'Blake Sample' },
      addedOn: new Date('2026-10-01T09:00:00Z'),
    },
  ],
}

let mockRequest: any
let mockError: any
let mockIsLoading: boolean
let mockIsFetching: boolean
const mockRefetch = vi.fn()
let mockScoring: any

vi.mock('@/src/store/features/demand-management/demand-management-api', () => ({
  useGetIntakeRequestQuery: () => ({
    data: mockRequest,
    error: mockError,
    isLoading: mockIsLoading,
    isFetching: mockIsFetching,
    refetch: mockRefetch,
  }),
  useGetNeedByBasesQuery: () => ({ data: [] }),
  useGetNeedByBasisFamiliesQuery: () => ({ data: [] }),
  useGetIntakeRequestActivitiesQuery: () => ({
    currentData: undefined,
    isLoading: false,
  }),
  useLazyGetIntakeRequestActivitiesQuery: () => [vi.fn()],
  useGetIntakeRequestScoringQuery: () => ({
    data: mockScoring,
    isLoading: false,
    isError: false,
  }),
  useScoreIntakeRequestMutation: () => [vi.fn(), { isLoading: false }],
  usePreviewIntakeRequestScoreMutation: () => [vi.fn(), { isLoading: false }],
  useRemoveIntakeRequestParticipantMutation: () => [
    vi.fn(),
    { isLoading: false },
  ],
  useAddIntakeRequestParticipantMutation: () => [vi.fn()],
  useAddIntakeRequestOutcomeMutation: () => [vi.fn()],
  useRemoveIntakeRequestOutcomeMutation: () => [vi.fn(), { isLoading: false }],
  useUpdateIntakeRequestMutation: () => [vi.fn()],
  useGetIntakeEmployeeOptionsQuery: () => ({ data: [] }),
  useGetIntakeChannelsQuery: () => ({ data: [] }),
  useGetIntakeRequestTagCategoriesQuery: () => ({ data: [] }),
  useTagIntakeRequestMutation: () => [vi.fn()],
  useUntagIntakeRequestMutation: () => [vi.fn()],
  useGetIntakeRequestStatusOptionsQuery: () => ({
    data: [],
    isFetching: false,
  }),
  useChangeIntakeRequestStatusMutation: () => [vi.fn(), { isLoading: false }],
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the request</div>,
}))

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={<div>Loading request</div>}>
        <IntakeRequestDetailsPage params={Promise.resolve({ key: '42' })} />
      </Suspense>,
    ),
  )

const details = (overrides: Record<string, unknown> = {}) => ({
  summary,
  substance,
  canEdit: false,
  canRemoveParticipants: false,
  canDelete: false,
  canReroute: false,
  canAddParticipants: false,
  canChangeStatus: false,
  canChangeAssignee: false,
  canChangeTags: false,
  canWithdraw: false,
  isDeskAgent: false,
  outcomes: [],
  canChangeOutcomes: false,
  ...overrides,
})

describe('IntakeRequestDetailsPage', () => {
  beforeEach(() => {
    mockSearchParams = new URLSearchParams()
    mockRequest = details()
    mockError = undefined
    mockIsLoading = false
    mockIsFetching = false
    mockRefetch.mockClear()
    vi.mocked(notFound).mockClear()
    mockReplace.mockClear()
  })

  it('says the detail is limited to the desk when the substance is withheld', async () => {
    // Arrange
    mockRequest = details({ substance: null })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText(
        'The detail of this request is limited to the IT desk.',
      ),
    ).toBeInTheDocument()
    expect(screen.queryByTestId('markdown')).not.toBeInTheDocument()
    expect(screen.queryByText('People')).not.toBeInTheDocument()
    expect(screen.queryByText('Score')).not.toBeInTheDocument()
    expect(screen.queryByText('Discussion')).not.toBeInTheDocument()
  })

  it('shows the description when the substance is readable', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText('The certificates expire in March.'),
    ).toBeInTheDocument()
    expect(screen.queryByText(/limited to the IT desk/)).not.toBeInTheDocument()
    expect(screen.getByText('Discussion')).toBeInTheDocument()
  })

  it('offers Edit only when the server says the reader may edit', async () => {
    // Arrange
    mockRequest = details({ canEdit: true })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Edit' }),
    ).toBeInTheDocument()
  })

  it('offers no Edit when the server does not allow it', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText('Rotate the VPN certificates'),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Edit' }),
    ).not.toBeInTheDocument()
  })

  it('offers Move to and Withdraw only where the server allows each', async () => {
    // Arrange
    mockRequest = details({ canChangeStatus: true })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: /Move to/ }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Withdraw Request' }),
    ).not.toBeInTheDocument()
  })

  it('shows the request’s tags to a reader who cannot change them', async () => {
    // Arrange
    mockRequest = details({})

    // Act
    await renderPage()

    // Assert
    expect(await screen.findByText('Payments')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Manage Tags' }),
    ).not.toBeInTheDocument()
  })

  it('offers Manage Tags only when the server allows it', async () => {
    // Arrange
    mockRequest = details({ canChangeTags: true })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Manage Tags' }),
    ).toBeInTheDocument()
  })

  describe('outcomes section', () => {
    beforeEach(() => {
      mockSearchParams = new URLSearchParams('section=outcomes')
    })

    it('offers Add Outcome when the server allows it', async () => {
      // Arrange
      mockRequest = details({ canChangeOutcomes: true })

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByRole('button', { name: 'Add Outcome' }),
      ).toBeInTheDocument()
    })

    it('holds Edit Deliverables while the request reloads', async () => {
      // Arrange
      mockRequest = details({
        canChangeOutcomes: true,
        outcomes: [
          {
            kind: 'ExistingProjectScope',
            targetId: 'p-1',
            project: { id: 'p-1', key: 'ATLAS', name: 'Atlas' },
            note: 'The export screen',
            deliverables: [],
            isScopeUndefined: false,
            addedBy: { id: 'e-9', key: 9, name: 'Morgan Agent' },
            addedOn: '2026-10-01T09:00:00Z',
          },
        ],
      })
      mockIsFetching = true

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByRole('button', { name: 'Edit Deliverables' }),
      ).toBeDisabled()
    })

    it('offers no Add Outcome when the server does not allow it', async () => {
      // Arrange
      mockRequest = details({ canChangeOutcomes: false })

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByText(
          'No outcome has been recorded for this request.',
        ),
      ).toBeInTheDocument()
      expect(
        screen.queryByRole('button', { name: 'Add Outcome' }),
      ).not.toBeInTheDocument()
    })
  })

  it('offers Change Assignee only when the server allows it', async () => {
    // Arrange
    mockRequest = details({ canChangeAssignee: true })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Change Assignee' }),
    ).toBeInTheDocument()
  })

  it('offers no Change Assignee when the server does not allow it', async () => {
    // Arrange
    mockRequest = details({ canChangeStatus: true })

    // Act
    await renderPage()

    // Assert
    await screen.findByRole('button', { name: /Move to/ })
    expect(
      screen.queryByRole('button', { name: 'Change Assignee' }),
    ).not.toBeInTheDocument()
  })

  it('offers the requester Withdraw when the server allows it', async () => {
    // Arrange
    mockRequest = details({ canWithdraw: true })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Withdraw Request' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Move to/ }),
    ).not.toBeInTheDocument()
  })

  it('offers to follow the request, as any reader can', async () => {
    // Act
    await renderPage()

    // Assert
    expect(await screen.findByTestId('follow')).toHaveAttribute(
      'data-owner',
      'demand.intake-request:r-42',
    )
  })

  it('leads back through the request’s desk, between Requests and the request', async () => {
    // Act
    await renderPage()

    // Assert
    const trail = (await screen.findAllByRole('navigation')).find((nav) =>
      within(nav).queryByRole('link', { name: 'Requests' }),
    )!
    expect(within(trail).getByRole('link', { name: 'IT' })).toHaveAttribute(
      'href',
      '/demand-management/desks/1',
    )
  })

  it('shows the status and the reason the requester reads', async () => {
    // Arrange
    mockRequest = details({
      summary: {
        ...summary,
        status: { id: 's-9', name: 'Declined', category: 'Removed', alias: 6 },
      },
      substance: { ...substance, statusReason: 'Budget went elsewhere' },
    })

    // Act
    await renderPage()

    // Assert
    expect((await screen.findAllByText('Declined')).length).toBeGreaterThan(0)
    expect(screen.getByText('Budget went elsewhere')).toBeInTheDocument()
  })

  it('takes a reader of a duplicate to the request it gives way to', async () => {
    // Arrange
    mockRequest = details({
      duplicateOf: { id: 'r-7', key: 7, title: 'Export invoices' },
    })

    // Act
    await renderPage()

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/demand-management/requests/7?duplicate=42',
    )
    expect(
      screen.queryByText('Rotate the VPN certificates'),
    ).not.toBeInTheDocument()
  })

  it('keeps an agent on a duplicate, linking to the request it gives way to', async () => {
    // Arrange — the Demand Management Admin with no linked employee works the desk but cannot change status
    mockRequest = details({
      isDeskAgent: true,
      duplicateOf: { id: 'r-7', key: 7, title: 'Export invoices' },
    })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('link', { name: '7 · Export invoices' }),
    ).toHaveAttribute('href', '/demand-management/requests/7')
    expect(mockReplace).not.toHaveBeenCalled()
  })

  it('keeps a reader on a duplicate whose surviving request they cannot see', async () => {
    // Arrange — the server names no surviving request to such a reader
    mockRequest = details({
      summary: {
        ...summary,
        status: { id: 's-7', name: 'Duplicate', category: 'Removed', alias: 7 },
      },
      duplicateOf: null,
    })

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText('Rotate the VPN certificates'),
    ).toBeInTheDocument()
    expect(mockReplace).not.toHaveBeenCalled()
  })

  it('says which duplicate brought the reader here', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('duplicate=12')

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByText(
        'Request 12 was marked a duplicate of this one, so you were brought here.',
      ),
    ).toBeInTheDocument()
  })

  it('treats a request the reader cannot see as not found', async () => {
    // Arrange
    mockRequest = undefined
    mockError = refused({ status: 404 })

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry when the request fails to load: %s', async (_, error) => {
    // Arrange
    mockRequest = undefined
    mockError = error
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load the request')).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).toBeNull()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it('offers a retry, not the earlier copy, when a reload fails', async () => {
    // Arrange
    mockError = refused({ status: 500 })

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.queryByText(summary.title)).toBeNull()
  })

  it.each([
    ['the first load', { isLoading: true, error: undefined, data: undefined }],
    [
      'a retry',
      { isLoading: false, error: refused({ status: 500 }), data: undefined },
    ],
  ])('shows the loading skeleton during %s', async (_, state) => {
    // Arrange
    mockIsLoading = state.isLoading
    mockIsFetching = true
    mockError = state.error
    mockRequest = state.data

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the request')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('holds Manage Tags while the request reloads', async () => {
    // Arrange
    mockRequest = details({ canChangeTags: true })
    mockIsFetching = true

    // Act
    await renderPage()

    // Assert
    expect(
      await screen.findByRole('button', { name: 'Manage Tags' }),
    ).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Manage tags' })).toBeNull()
  })

  it.each([
    [true, true],
    [false, false],
  ])(
    'offers Move to Another Desk only where the server allows it (canReroute %s)',
    async (canReroute, expected) => {
      // Arrange
      mockRequest = details({ canReroute })

      // Act
      await renderPage()

      // Assert
      await screen.findByTestId('page-actions')
      expect(
        screen.queryByRole('button', { name: 'Move to Another Desk' }) !== null,
      ).toBe(expected)
    },
  )

  describe('people section', () => {
    beforeEach(() => {
      mockSearchParams = new URLSearchParams('section=participants')
    })

    it('offers Add Participant and Remove only where the server allows each', async () => {
      // Arrange
      mockRequest = details({
        canAddParticipants: true,
        canRemoveParticipants: false,
      })

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByRole('button', { name: 'Add Participant' }),
      ).toBeInTheDocument()
      expect(
        screen.queryByRole('button', { name: 'Remove' }),
      ).not.toBeInTheDocument()
    })

    it('lets an agent remove a participant but never the requester', async () => {
      // Arrange
      mockRequest = details({ canRemoveParticipants: true })

      // Act
      await renderPage()

      // Assert
      expect(await screen.findByText('Blake Sample')).toBeInTheDocument()
      expect(screen.getAllByRole('button', { name: 'Remove' })).toHaveLength(1)
      expect(
        screen.queryByRole('button', { name: 'Add Participant' }),
      ).not.toBeInTheDocument()
    })
  })

  describe('score section', () => {
    const model = {
      id: 'm-1',
      key: 1,
      name: 'WSJF',
      description: 'Weighted shortest job first',
      state: { id: 2, name: 'Active' },
      criteria: [],
      scales: [],
      outputs: [],
    }
    const score = (sequence: number, primaryValue: number) => ({
      id: `s-${sequence}`,
      sequence,
      primaryValue,
      scoredOn: new Date('2026-10-01T09:00:00Z'),
      scoredBy: { id: 'e-3', key: 3, name: 'Casey Agent' },
      scoringModel: { id: 'm-1', key: 1, name: 'WSJF' },
      ratings: [],
      outputs: [
        {
          token: 'WSJF',
          name: 'WSJF',
          value: primaryValue,
          isPrimary: true,
          order: 1,
        },
      ],
    })

    beforeEach(() => {
      mockSearchParams = new URLSearchParams('section=score')
      mockScoring = undefined
    })

    it('shows the current score, its rank on the desk and the earlier scores', async () => {
      // Arrange
      mockRequest = details()
      mockScoring = {
        scoringModel: model,
        scoringModelArchived: false,
        canScore: false,
        scores: [score(2, 3.3), score(1, 1.6)],
        deskRank: { position: 2, of: 7 },
      }

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByText('2nd of 7 open requests on this desk'),
      ).toBeInTheDocument()
      expect(screen.getByText('Earlier Scores')).toBeInTheDocument()
      expect(screen.getByText('1.60')).toBeInTheDocument()
      expect(
        screen.queryByRole('button', { name: 'Re-score' }),
      ).not.toBeInTheDocument()
    })

    it('offers Re-score only when the server says the reader may score', async () => {
      // Arrange
      mockRequest = details()
      mockScoring = {
        scoringModel: model,
        scoringModelArchived: false,
        canScore: true,
        scores: [score(1, 1.6)],
      }

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByRole('button', { name: 'Re-score' }),
      ).toBeInTheDocument()
    })

    it('says so when the desk does not score its requests', async () => {
      // Arrange
      mockRequest = details()
      mockScoring = { scoringModelArchived: false, canScore: false, scores: [] }

      // Act
      await renderPage()

      // Assert
      expect(
        await screen.findByText(
          "This request's desk does not score its requests.",
        ),
      ).toBeInTheDocument()
    })
  })
})
