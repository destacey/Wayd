import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { VersionDto } from '@/src/services/api/wayd.schemas'
import EditVersionForm from './edit-version-form'

const version = {
  id: 'version-1',
  key: 4,
  product: { id: 'product-1', key: 7, name: 'Wayd API' },
  number: '4.8.2',
  name: 'Spring hardening',
  // Set by an import. Nothing in this form can edit it.
  sequence: 30,
  status: { id: 'status-1', name: 'Planned', category: 'Proposed', alias: 0 },
} as unknown as VersionDto

const updateVersion = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// The editor needs a browser layout jsdom lacks.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() => (
    <textarea data-testid="markdown-editor" />
  )) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useUpdateVersionMutation: (() => [
      updateVersion,
    ]) as unknown as typeof import('@/src/store/features/product-management/versions-api').useUpdateVersionMutation,
  }),
)

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <EditVersionForm
        version={version}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('EditVersionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    updateVersion.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('does not ask for the dates', async () => {
    // Each date carries a rule the aggregate enforces — cutting is one-way, releasing cannot precede
    // cutting — so each has its own action rather than a field here.
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.queryByText('Cut Date')).not.toBeInTheDocument()
    expect(screen.queryByText('Released Date')).not.toBeInTheDocument()
  })

  it('keeps a sequence it cannot edit', async () => {
    // The update is a whole-record overwrite, so a field this form omits is cleared rather than left
    // alone. Sequence has no input here, so it has to be carried through explicitly or saving a
    // rename would silently drop an ordering an import had set.
    // Arrange
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(updateVersion).toHaveBeenCalledWith(
      expect.objectContaining({
        id: version.id,
        cacheKey: version.key,
        request: expect.objectContaining({ sequence: 30 }),
      }),
    )
    expect(mockSuccess).toHaveBeenCalledWith('Version updated successfully.')
  })

  it('marks the version label when the API refuses it', async () => {
    // Arrange
    updateVersion.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Version: ['This product already has version 4.8.2.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    expect(
      await screen.findByText('This product already has version 4.8.2.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the version. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    updateVersion.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
