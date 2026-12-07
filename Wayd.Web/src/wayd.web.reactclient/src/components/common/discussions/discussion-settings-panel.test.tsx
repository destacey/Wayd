import { act, fireEvent, render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import DiscussionSettingsPanel from './discussion-settings-panel'

const mockUseGetDiscussionSettingsQuery = vi.fn()
// The settings load is the boundary; no request leaves the test.
vi.mock(
  import('@/src/store/features/common/discussions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetDiscussionSettingsQuery: (args: unknown) =>
        mockUseGetDiscussionSettingsQuery(args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/discussions-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/discussions-api')
    >),
  }),
)

// The form has its own tests; here it only has to open.
vi.mock(import('./change-discussion-settings-form'), () => ({
  default: () => <div>settings form</div>,
}))

const settings = {
  channelType: 'demand.intake-request',
  scopeId: 'd-1',
  internalNotesEnabled: false,
  mentionsGrantAccess: true,
  isInherited: false,
  supportsInternalNotes: true,
  supportsMentionAccess: true,
  canManage: false,
}

const query = (overrides: Record<string, unknown> = {}) => ({
  data: settings,
  isLoading: false,
  isFetching: false,
  refetch: vi.fn(),
  ...overrides,
})

const renderPanel = () =>
  render(
    <DiscussionSettingsPanel
      channelType="demand.intake-request"
      scopeId="d-1"
      scopeName="IT Help Desk"
    />,
  )

describe('DiscussionSettingsPanel', () => {
  beforeEach(() => {
    mockUseGetDiscussionSettingsQuery.mockReset()
  })

  it('asks for the scope it is given', () => {
    // Arrange
    mockUseGetDiscussionSettingsQuery.mockReturnValue(query())

    // Act
    renderPanel()

    // Assert
    expect(mockUseGetDiscussionSettingsQuery).toHaveBeenCalledWith({
      channelType: 'demand.intake-request',
      scopeId: 'd-1',
    })
  })

  it('says what each setting does', () => {
    // Arrange
    mockUseGetDiscussionSettingsQuery.mockReturnValue(query())

    // Act
    renderPanel()

    // Assert
    expect(
      screen.getByText('Internal notes are off: nobody can post a new one.'),
    ).toBeInTheDocument()
    expect(
      screen.getByText('Mentioning someone can give them access.'),
    ).toBeInTheDocument()
  })

  it('offers no change to someone who cannot manage them', () => {
    // Arrange
    mockUseGetDiscussionSettingsQuery.mockReturnValue(query())

    // Act
    renderPanel()

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Change Conversation Settings' }),
    ).toBeNull()
  })

  it('offers a change to someone who can, and says when they are inherited', () => {
    // Arrange
    mockUseGetDiscussionSettingsQuery.mockReturnValue(
      query({ data: { ...settings, canManage: true, isInherited: true } }),
    )

    // Act
    renderPanel()

    // Assert
    expect(
      screen.getByRole('button', { name: 'Change Conversation Settings' }),
    ).toBeInTheDocument()
    expect(screen.getByText('Following the default.')).toBeInTheDocument()
  })

  it('offers Retry when the settings cannot be loaded', async () => {
    // Arrange
    const failed = query({ data: undefined, error: refused({ status: 500 }) })
    mockUseGetDiscussionSettingsQuery.mockReturnValue(failed)
    renderPanel()

    // Act
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    })

    // Assert
    expect(
      screen.getByText('Could not load the conversation settings.'),
    ).toBeInTheDocument()
    expect(failed.refetch).toHaveBeenCalled()
  })

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange
    mockUseGetDiscussionSettingsQuery.mockReturnValue(
      query({
        data: undefined,
        isLoading: true,
        isFetching: true,
        error: refused({ status: 500 }),
      }),
    )

    // Act
    renderPanel()

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('says when mentions cannot give access', () => {
    // Arrange
    mockUseGetDiscussionSettingsQuery.mockReturnValue(
      query({ data: { ...settings, mentionsGrantAccess: false } }),
    )

    // Act
    renderPanel()

    // Assert
    expect(
      screen.getByText(
        'Only people who already have the record can be mentioned.',
      ),
    ).toBeInTheDocument()
  })
})
