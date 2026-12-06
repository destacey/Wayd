import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ReleaseDto } from '@/src/services/api/wayd.schemas'
import SetReleaseContentsForm from './set-release-contents-form'

const setContents = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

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
    useSetReleaseContentsMutation: (() => [
      setContents,
    ]) as unknown as typeof import('@/src/store/features/product-management/releases-api').useSetReleaseContentsMutation,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/release-packages-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetReleasePackagesQuery: (() => ({
      data: [],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useGetReleasePackagesQuery,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetVersionsQuery: (() => ({
      data: [],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/versions-api').useGetVersionsQuery,
  }),
)

const release = {
  id: '11111111-1111-1111-1111-111111111111',
  key: 3,
  versions: [{ version: { id: 'version-1', key: 2, name: '4.10.0' } }],
  packages: [{ package: { id: 'package-1', key: 5, name: 'Suite 2026.07' } }],
} as unknown as ReleaseDto

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <SetReleaseContentsForm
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

describe('SetReleaseContentsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    setContents.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('sends every version and package for the release by id', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(setContents).toHaveBeenCalledWith({
      id: release.id,
      cacheKey: release.key,
      request: { versionIds: ['version-1'], packageIds: ['package-1'] },
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Release contents updated successfully.',
    )
  })

  it.each([
    ['VersionIds[0]', 'The version is already carried by another release.'],
    ['PackageIds[0]', 'The package has been withdrawn.'],
  ])('marks the picker when the API refuses %s', async (key, refusal) => {
    // Arrange — one picker holds both lists the request sends.
    setContents.mockReturnValue({
      unwrap: () =>
        Promise.reject(refused({ status: 422, errors: { [key]: [refusal] } })),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    expect(await screen.findByText(refusal)).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the contents. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange — a release already released is refused with a 400.
    setContents.mockReturnValue({ unwrap: () => Promise.reject(error) })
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
