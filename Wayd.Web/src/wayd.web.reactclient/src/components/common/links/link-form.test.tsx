import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import LinkForm from './link-form'

const mockMessage = { success: vi.fn(), error: vi.fn() }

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

const mockCreate = vi.fn()
const mockUpdate = vi.fn()
// The saves are the boundary under test; no request leaves the test.
vi.mock(
  import('@/src/store/features/common/links-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreateLinkMutation: () => [mockCreate],
      useUpdateLinkMutation: () => [mockUpdate],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/links-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/links-api')
    >),
  }),
)

const owner = { ownerType: 'ppm.project' as const, ownerId: 'project-1' }

const existing = {
  id: 'link-1',
  ownerType: owner.ownerType,
  ownerId: owner.ownerId,
  name: 'Charter',
  url: 'https://example.com/charter',
}

const succeeds = (data?: unknown) => ({ unwrap: () => Promise.resolve(data) })
const fails = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const fill = async (name: string, url: string) => {
  const nameInput = screen.getByLabelText('Name')
  const urlInput = screen.getByLabelText('URL')
  await userEvent.clear(nameInput)
  await userEvent.type(nameInput, name)
  await userEvent.clear(urlInput)
  await userEvent.type(urlInput, url)
}

const save = (label: string) =>
  userEvent.click(screen.getByRole('button', { name: label }))

describe('LinkForm', () => {
  const onFormComplete = vi.fn()

  beforeEach(() => {
    vi.clearAllMocks()
    mockCreate.mockReturnValue(succeeds('link-2'))
    mockUpdate.mockReturnValue(succeeds())
  })

  const renderForm = (link?: typeof existing) =>
    render(
      <LinkForm
        owner={owner}
        link={link}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

  it('adds a link to the record it was opened for', async () => {
    // Arrange
    renderForm()
    await fill('Wiki', 'https://example.com/wiki')

    // Act
    await save('Create')

    // Assert
    expect(mockCreate).toHaveBeenCalledWith({
      ...owner,
      request: { name: 'Wiki', url: 'https://example.com/wiki' },
    })
    expect(mockUpdate).not.toHaveBeenCalled()
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockMessage.success).toHaveBeenCalledWith(
      'Successfully created link.',
    )
  })

  it('opens on the link it changes, and saves it under its id', async () => {
    // Arrange
    renderForm(existing)
    expect(screen.getByLabelText('Name')).toHaveValue('Charter')
    expect(screen.getByLabelText('URL')).toHaveValue(
      'https://example.com/charter',
    )
    await fill('Project charter', 'https://example.com/v2')

    // Act
    await save('Save')

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith({
      ...owner,
      linkId: 'link-1',
      request: { name: 'Project charter', url: 'https://example.com/v2' },
    })
    expect(mockCreate).not.toHaveBeenCalled()
  })

  it('refuses an address that is not a web address before asking the server', async () => {
    // Arrange
    renderForm()
    await fill('Wiki', 'not an address')

    // Act
    await save('Create')

    // Assert
    expect(mockCreate).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it("marks the field the server's validation names, and stays open", async () => {
    // Arrange
    mockCreate.mockReturnValue(
      fails(
        refused({
          status: 422,
          errors: { Url: ['A link needs a full web address.'] },
        }),
      ),
    )
    renderForm()
    await fill('Wiki', 'https://example.com/wiki')

    // Act
    vi.useFakeTimers({ shouldAdvanceTime: true })
    try {
      await save('Create')
      await act(() => vi.advanceTimersByTimeAsync(100))
      await act(() => vi.advanceTimersByTimeAsync(100))
    } finally {
      vi.useRealTimers()
    }

    // Assert
    expect(
      screen.getByText('A link needs a full web address.'),
    ).toBeInTheDocument()
    expect(mockMessage.error).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while creating the link.'),
  )(
    'says once why an add failed, and stays open: %s',
    async (_, error, shown) => {
      // Arrange
      mockCreate.mockReturnValue(fails(error))
      renderForm()
      await fill('Wiki', 'https://example.com/wiki')

      // Act
      await save('Create')

      // Assert
      await waitFor(() => expect(mockMessage.error).toHaveBeenCalledWith(shown))
      expect(mockMessage.error).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('says something when a change fails with no reason meant for the person', async () => {
    // Arrange
    mockUpdate.mockReturnValue(fails(refused({ status: 404 })))
    renderForm(existing)

    // Act
    await save('Save')

    // Assert
    await waitFor(() =>
      expect(mockMessage.error).toHaveBeenCalledWith(
        'An unexpected error occurred while updating the link.',
      ),
    )
  })
})
