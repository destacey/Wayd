import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ReleaseDto } from '@/src/services/api/wayd.schemas'
import EditReleaseForm from './edit-release-form'

const release = {
  id: 'release-1',
  key: 3,
  version: '2026.07',
  name: 'Summer',
  // Set by an import. Nothing in this form can edit it.
  sequence: 12,
} as unknown as ReleaseDto

const updateRelease = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// The editor needs a browser layout jsdom lacks.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() => (
    <textarea data-testid="markdown-editor" />
  )) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

// The picker loads the product tree, which these tests do not supply.
vi.mock(
  import('@/src/app/product-management/_components'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ProductTreeSelect: (() =>
      null) as unknown as typeof import('@/src/app/product-management/_components').ProductTreeSelect,
  }),
)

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
  import('@/src/store/features/product-management/releases-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useUpdateReleaseMutation: (() => [
      updateRelease,
    ]) as unknown as typeof import('@/src/store/features/product-management/releases-api').useUpdateReleaseMutation,
  }),
)

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <EditReleaseForm
        release={release}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('EditReleaseForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    updateRelease.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('saves the release by id, keeping a sequence it cannot edit', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(updateRelease).toHaveBeenCalledWith(
      expect.objectContaining({
        id: release.id,
        cacheKey: release.key,
        request: expect.objectContaining({ sequence: 12 }),
      }),
    )
    expect(mockSuccess).toHaveBeenCalledWith('Release updated successfully.')
  })

  it('marks the version label when the API refuses it', async () => {
    // Arrange
    updateRelease.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Version: ['Another release already uses 2026.07.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    expect(
      await screen.findByText('Another release already uses 2026.07.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the release. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    updateRelease.mockReturnValue({ unwrap: () => Promise.reject(error) })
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
