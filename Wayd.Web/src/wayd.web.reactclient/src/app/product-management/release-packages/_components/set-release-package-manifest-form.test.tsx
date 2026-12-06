import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ReleasePackageDto } from '@/src/services/api/wayd.schemas'
import SetReleasePackageManifestForm from './set-release-package-manifest-form'

const setManifest = vi.fn()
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
  import('@/src/store/features/product-management/release-packages-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useSetReleasePackageManifestMutation: (() => [
      setManifest,
    ]) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useSetReleasePackageManifestMutation,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetProductsQuery: (() => ({
      data: [],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/products-api').useGetProductsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetVersionsQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/product-management/versions-api').useGetVersionsQuery,
  }),
)

const releasePackage = {
  id: '11111111-1111-1111-1111-111111111111',
  key: 4,
  components: [
    {
      product: { id: 'product-1', key: 1, name: 'Portal' },
      versionRecord: { id: 'version-1', key: 2, name: '4.10.0' },
      version: '4.10.0',
      kind: 'Application',
    },
  ],
} as unknown as ReleasePackageDto

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <SetReleasePackageManifestForm
        releasePackage={releasePackage}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('SetReleasePackageManifestForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    setManifest.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('sends the whole manifest for the package by id', async () => {
    // Arrange
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(setManifest).toHaveBeenCalledWith({
      id: releasePackage.id,
      cacheKey: releasePackage.key,
      request: {
        components: [
          {
            productId: 'product-1',
            versionId: 'version-1',
            version: '4.10.0',
            kind: 'Application',
          },
        ],
      },
    })
    expect(mockSuccess).toHaveBeenCalledWith('Manifest updated successfully.')
  })

  it('marks the editor when the API refuses one of its lines', async () => {
    // Arrange — the API names the line and property; the editor holds every line.
    setManifest.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: {
              'Components[0].VersionId': [
                'The version belongs to another product.',
              ],
            },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await clickSave()

    // Assert
    expect(
      await screen.findByText('The version belongs to another product.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the manifest. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange — a package already released is refused with a 400.
    setManifest.mockReturnValue({ unwrap: () => Promise.reject(error) })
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
