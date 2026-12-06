import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import StartDeploymentForm from './start-deployment-form'

const startDeployment = vi.fn()
const errorMessage = vi.fn()
const successMessage = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: errorMessage,
    success: successMessage,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(
  import('@/src/store/features/product-management/deployments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useStartDeploymentMutation: (() => [
      startDeployment,
    ]) as unknown as typeof import('@/src/store/features/product-management/deployments-api').useStartDeploymentMutation,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetVersionsQuery: (() => ({
      data: [
        {
          id: 'version-1',
          key: 3,
          number: '4.8.2',
          product: { id: 'product-1', key: 7, name: 'Wayd API' },
        },
      ],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/versions-api').useGetVersionsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/release-packages-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetReleasePackagesQuery: (() => ({
      data: [{ id: 'package-1', key: 4, version: '2026.04' }],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useGetReleasePackagesQuery,
  }),
)

const getEnvironments = vi.fn((_request?: { isActive?: boolean }) => ({
  data: [
    {
      id: 'environment-1',
      key: 5,
      name: 'Production',
      category: 'Production',
      ringOrder: 4,
      isActive: true,
      deploymentCount: 12,
    },
  ],
  isLoading: false,
}))

vi.mock(
  import('@/src/store/features/product-management/deployment-environments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetDeploymentEnvironmentsQuery: ((request?: { isActive?: boolean }) =>
      getEnvironments(
        request,
      )) as unknown as typeof import('@/src/store/features/product-management/deployment-environments-api').useGetDeploymentEnvironmentsQuery,
  }),
)

/**
 * The live form instance, so a test can put the form into a state the UI alone cannot reach.
 * Assigned on every render, from the real hook.
 */
let capturedForm: { setFieldsValue: (values: object) => void } | undefined

vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const hooks = await (
    await import('@/src/hooks/use-modal-form-test-utils')
  ).alwaysValidModalForm(importOriginal)
  return {
    ...hooks,
    useModalForm: ((options) => {
      const result = hooks.useModalForm(options)
      capturedForm = result.form
      return result
    }) as typeof hooks.useModalForm,
  }
})

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <StartDeploymentForm
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const save = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Start' }))
}

/**
 * Finds a Select by its form field rather than its label.
 *
 * The Segmented toggle renders radios labeled "Version" and "Package" as well, so a label lookup is
 * ambiguous; antd's Selects carry no accessible name of their own. The id antd derives from the form
 * name and the field name identifies each one exactly.
 */
const queryPicker = (field: string) =>
  document.querySelector<HTMLElement>(`#start-deployment-form_${field}`)

const picker = (field: string) => {
  const element = queryPicker(field)
  if (!element) throw new Error(`No picker for field "${field}"`)
  return element
}

const pickOption = async (field: string, optionText: string) => {
  await userEvent.click(picker(field))
  await userEvent.click(await screen.findByTitle(optionText))
}

/**
 * Moves the Segmented toggle.
 *
 * Its radio input sits behind the visible label with `pointer-events: none`, which user-event
 * refuses to click, so the click goes to the label the way a person's would.
 */
const toggleTo = async (value: 'Version' | 'Package') => {
  const input = screen.getByRole('radio', { name: value })
  await userEvent.click(input.closest('label') as HTMLElement)
}

beforeEach(() => {
  vi.clearAllMocks()
  startDeployment.mockReturnValue({
    unwrap: () => Promise.resolve({ id: 'deployment-1', key: 9 }),
  })
})

describe('StartDeploymentForm', () => {
  it('offers one picker at a time rather than two optional ones', async () => {
    // Arrange / Act
    await renderForm()

    // Assert — the API validates VersionId XOR PackageId in three places, so the form makes the
    // invalid combinations unexpressible rather than merely discouraged.
    expect(picker('versionId')).toBeInTheDocument()
    expect(queryPicker('packageId')).toBeNull()
  })

  it('swaps the picker when the toggle moves', async () => {
    // Arrange
    await renderForm()

    // Act
    await toggleTo('Package')

    // Assert
    expect(picker('packageId')).toBeInTheDocument()
    expect(queryPicker('versionId')).toBeNull()
  })

  it('sends only the version when deploying a version', async () => {
    // Arrange
    await renderForm()
    await pickOption('versionId', 'Wayd API 4.8.2')
    await pickOption('environmentId', 'Production (Production)')

    // Act
    await save()

    // Assert
    await waitFor(() => expect(startDeployment).toHaveBeenCalledTimes(1))
    const request = startDeployment.mock.calls[0][0]
    expect(request.versionId).toBe('version-1')
    expect(request.packageId).toBeUndefined()
  })

  it('sends only the package when deploying a package', async () => {
    // Arrange
    await renderForm()
    await toggleTo('Package')
    await pickOption('packageId', '2026.04')
    await pickOption('environmentId', 'Production (Production)')

    // Act
    await save()

    // Assert
    await waitFor(() => expect(startDeployment).toHaveBeenCalled())
    const request = startDeployment.mock.calls[0][0]
    expect(request.packageId).toBe('package-1')
    expect(request.versionId).toBeUndefined()
  })

  it('never sends both, even after a version was picked and the toggle moved', async () => {
    // Arrange — the case a pair of optional pickers would get wrong: a value chosen under the old
    // toggle position must not travel alongside the new one.
    await renderForm()
    await pickOption('versionId', 'Wayd API 4.8.2')
    await toggleTo('Package')
    await pickOption('packageId', '2026.04')
    await pickOption('environmentId', 'Production (Production)')

    // Act
    await save()

    // Assert
    await waitFor(() => expect(startDeployment).toHaveBeenCalled())
    const request = startDeployment.mock.calls[0][0]
    expect(request.packageId).toBe('package-1')
    expect(request.versionId).toBeUndefined()
  })

  it('sends only the toggled side even when the form still holds the other', async () => {
    // Arrange — a stale value is injected directly, standing in for any path that leaves one behind
    // (a restored draft, or a later field added without a matching clear). Clearing the other field
    // as the toggle moves, deriving the request from the toggle, and the hook submitting only the
    // mounted fields each keep it out; this pins that none of them has been lost alone.
    await renderForm()
    await toggleTo('Package')
    await pickOption('packageId', '2026.04')
    await pickOption('environmentId', 'Production (Production)')

    capturedForm!.setFieldsValue({ versionId: 'version-1' })

    // Act
    await save()

    // Assert — whatever the form holds, the request names exactly the toggled side.
    await waitFor(() => expect(startDeployment).toHaveBeenCalled())
    const request = startDeployment.mock.calls[0][0]
    expect(request.packageId).toBe('package-1')
    expect(request.versionId).toBeUndefined()
  })

  it('offers only active environments', async () => {
    // Arrange / Act
    await renderForm()

    // Assert — the handler refuses an inactive environment, so a retired one in the list would turn
    // that into a failed submit rather than an unavailable choice.
    expect(getEnvironments).toHaveBeenCalledWith({ isActive: true })
  })

  it('marks the environment when the API refuses it', async () => {
    // Arrange
    startDeployment.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { EnvironmentId: ['The environment is not active.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()
    await pickOption('versionId', 'Wayd API 4.8.2')
    await pickOption('environmentId', 'Production (Production)')

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('The environment is not active.'),
    ).toBeInTheDocument()
    expect(errorMessage).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while starting the deployment. Please try again.',
    ),
  )('stays open when the start fails: %s', async (_, error, shown) => {
    // Arrange
    startDeployment.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()
    await pickOption('versionId', 'Wayd API 4.8.2')
    await pickOption('environmentId', 'Production (Production)')

    // Act
    await save()

    // Assert
    await waitFor(() => expect(errorMessage).toHaveBeenCalledWith(shown))
    expect(errorMessage).toHaveBeenCalledTimes(1)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
