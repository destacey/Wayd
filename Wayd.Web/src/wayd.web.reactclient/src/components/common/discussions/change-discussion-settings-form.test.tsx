import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import ChangeDiscussionSettingsForm from './change-discussion-settings-form'

const mockMessage = { error: vi.fn(), success: vi.fn(), warning: vi.fn() }

// The hook asks the auth context for permission claims; the rest of it is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The toasts are what the person is told, so the test reads them.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => mockMessage,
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

// The real useModalForm, valid from the start: jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The save is the boundary under test; no request leaves the test.
const mockSaveSettings = vi.fn()
vi.mock(
  import('@/src/store/features/common/discussions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useSaveDiscussionSettingsMutation: () => [mockSaveSettings],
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

const deskSettings = {
  channelType: 'demand.intake-request',
  scopeId: 'd-1',
  internalNotesEnabled: true,
  mentionsGrantAccess: true,
  isInherited: true,
  supportsInternalNotes: true,
  supportsMentionAccess: true,
  canManage: true,
}

const mockOnFormComplete = vi.fn()

const renderForm = async (settings = deskSettings) =>
  await act(async () =>
    render(
      <ChangeDiscussionSettingsForm
        settings={settings as any}
        scopeName="IT Help Desk"
        onFormComplete={mockOnFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const failWith = (error: unknown) =>
  mockSaveSettings.mockReturnValue({ unwrap: () => Promise.reject(error) })

const submit = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
}

describe('ChangeDiscussionSettingsForm', () => {
  beforeEach(() => {
    mockSaveSettings.mockReset()
    mockOnFormComplete.mockReset()
    Object.values(mockMessage).forEach((fn) => fn.mockReset())
    mockSaveSettings.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('saves the settings as shown', async () => {
    // Arrange
    await renderForm()

    // Act
    await submit()

    // Assert
    expect(mockSaveSettings).toHaveBeenCalledWith({
      channelType: 'demand.intake-request',
      scopeId: 'd-1',
      internalNotesEnabled: true,
      mentionsGrantAccess: true,
    })
    await waitFor(() => expect(mockOnFormComplete).toHaveBeenCalled())
  })

  it('saves internal notes turned off', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Internal Notes' }),
    )
    await submit()

    // Assert
    expect(mockSaveSettings).toHaveBeenCalledWith(
      expect.objectContaining({ internalNotesEnabled: false }),
    )
  })

  it('offers only the settings the kind of record supports', async () => {
    // Arrange
    await renderForm({
      ...deskSettings,
      internalNotesEnabled: false,
      mentionsGrantAccess: false,
      supportsInternalNotes: false,
      supportsMentionAccess: false,
    })

    // Act
    await submit()

    // Assert
    expect(screen.queryByRole('switch', { name: 'Internal Notes' })).toBeNull()
    expect(
      screen.queryByRole('switch', { name: 'Mentions Give Access' }),
    ).toBeNull()
    expect(mockSaveSettings).toHaveBeenCalledWith(
      expect.objectContaining({
        internalNotesEnabled: false,
        mentionsGrantAccess: false,
      }),
    )
  })

  it('saves mentions turned off', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Mentions Give Access' }),
    )
    await submit()

    // Assert
    expect(mockSaveSettings).toHaveBeenCalledWith(
      expect.objectContaining({ mentionsGrantAccess: false }),
    )
  })

  it('marks the setting the server refused, and stays open', async () => {
    // Arrange
    vi.useFakeTimers({ shouldAdvanceTime: true })
    try {
      failWith(
        refused({
          status: 422,
          errors: {
            InternalNotesEnabled: ['Internal notes are not offered here.'],
          },
        }),
      )
      await renderForm()

      // Act
      await submit()
      await act(() => vi.advanceTimersByTimeAsync(100))
      await act(() => vi.advanceTimersByTimeAsync(100))

      // Assert
      expect(
        screen.getByText('Internal notes are not offered here.'),
      ).toBeInTheDocument()
      expect(mockMessage.error).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      )
      expect(mockOnFormComplete).not.toHaveBeenCalled()
    } finally {
      vi.useRealTimers()
    }
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The rule was broken.' }),
      'The rule was broken.',
    ],
    [
      'a 403 shows its fallback',
      refused({ status: 403, detail: 'Forbidden' }),
      'Failed to save the conversation settings.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to save the conversation settings.',
    ],
  ])('stays open and says once why: %s', async (_, error, shown) => {
    // Arrange
    failWith(error)
    await renderForm()

    // Act
    await submit()

    // Assert
    await waitFor(() => expect(mockMessage.error).toHaveBeenCalledWith(shown))
    expect(mockMessage.error).toHaveBeenCalledTimes(1)
    expect(mockOnFormComplete).not.toHaveBeenCalled()
  })

  it('closes when someone else saved first, so their change is not saved over unseen', async () => {
    // Arrange
    failWith(refused({ status: 409, detail: 'The settings changed.' }))
    await renderForm()

    // Act
    await submit()

    // Assert
    await waitFor(() => expect(mockOnFormComplete).toHaveBeenCalled())
    expect(mockMessage.warning).toHaveBeenCalledWith(
      'Someone else changed these settings. Review them and try again.',
    )
    expect(mockMessage.error).not.toHaveBeenCalled()
  })
})
