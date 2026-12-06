import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import PersonalAccessTokens from './personal-access-tokens'

const mockError = vi.fn()
const mockCreateToken = vi.fn()
const mockRefetch = vi.fn()
let mockTokensQuery: { error?: unknown; isFetching?: boolean } = {}

// The hooks ask only for a permission check; nothing here names one. Not spread from the real module, which would bind the hooks to the real useAuth.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the tab and its dialogs show.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

// The real useModalForm, valid from the start because jsdom never refires Form.useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The token list and the create call; the row actions are not exercised here.
vi.mock(
  import('@/src/store/features/user-management/personal-access-tokens-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetMyPersonalAccessTokensQuery: () => ({
        data: [],
        isLoading: false,
        isFetching: false,
        error: undefined,
        ...mockTokensQuery,
        refetch: mockRefetch,
      }),
      useCreatePersonalAccessTokenMutation: () => [mockCreateToken],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/personal-access-tokens-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/personal-access-tokens-api')
    >),
  }),
)

/** The open dialog with this title; antd gives every dialog the same label id under test, so its name cannot find it. */
const dialogTitled = (title: string) =>
  screen
    .queryAllByRole('dialog')
    .find((dialog) => within(dialog).queryByText(title))

const createToken = async () => {
  await userEvent.click(
    screen.getByRole('button', { name: /Create New Token/ }),
  )
  await userEvent.type(screen.getByLabelText('Token Name'), 'Reports')
  await userEvent.click(screen.getByRole('button', { name: 'Create' }))
}

describe('PersonalAccessTokens', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockTokensQuery = {}
  })

  it('shows the new secret once, and closing it closes the create form too', async () => {
    // Arrange
    mockCreateToken.mockReturnValue({
      unwrap: () =>
        Promise.resolve({
          id: 't-1',
          name: 'Reports',
          token: 'secret-value',
          expiresAt: '2027-01-01T00:00:00Z',
          scope: 'Write',
        }),
    })
    render(<PersonalAccessTokens />)

    // Act
    await createToken()

    // Assert
    const shown = dialogTitled('Token Created Successfully')!
    expect(within(shown).getAllByText('secret-value')).toHaveLength(1)
    await userEvent.click(within(shown).getByRole('button', { name: 'Close' }))
    expect(screen.queryByText('secret-value')).not.toBeInTheDocument()
    expect(dialogTitled('Create Personal Access Token')).toBeUndefined()
  })

  it('keeps the new secret on screen when the list fails to reload', async () => {
    // Arrange
    mockCreateToken.mockReturnValue({
      unwrap: () =>
        Promise.resolve({
          id: 't-1',
          name: 'Reports',
          token: 'secret-value',
          expiresAt: '2027-01-01T00:00:00Z',
          scope: 'Write',
        }),
    })
    const { rerender } = render(<PersonalAccessTokens />)
    await createToken()

    // Act — the create's invalidation refetches the list, and that fails.
    mockTokensQuery = { error: refused({ status: 500 }) }
    rerender(<PersonalAccessTokens />)

    // Assert
    expect(
      screen.getByText('Failed to load personal access tokens'),
    ).toBeInTheDocument()
    const shown = dialogTitled('Token Created Successfully')!
    expect(within(shown).getAllByText('secret-value')).toHaveLength(1)
  })

  it('shows no secret, and keeps the create form, when the create fails', async () => {
    // Arrange
    mockCreateToken.mockReturnValue({
      unwrap: () => Promise.reject(refused({ status: 500 })),
    })
    render(<PersonalAccessTokens />)

    // Act
    await createToken()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(dialogTitled('Token Created Successfully')).toBeUndefined()
    expect(dialogTitled('Create Personal Access Token')).toBeDefined()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'Tokens are turned off.' }),
      'Tokens are turned off.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load personal access tokens',
    ],
  ])(
    'offers a retry, not an empty list, when the tokens fail to load: %s',
    async (_, error, shown) => {
      // Arrange
      mockTokensQuery = { error }
      render(<PersonalAccessTokens />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(screen.getByText(shown)).toBeInTheDocument()
      expect(screen.queryByText('No PATs found.')).not.toBeInTheDocument()
      expect(mockRefetch).toHaveBeenCalledTimes(1)
    },
  )
})
