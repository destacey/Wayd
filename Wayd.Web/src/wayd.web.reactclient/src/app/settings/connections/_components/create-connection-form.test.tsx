import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ConnectorType } from '@/src/types/connectors'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import CreateConnectionForm, {
  buildCreateRequest,
  CreateConnectionFormValues,
  getDiscriminator,
} from './create-connection-form'

const mockCreate = vi.fn()
const mockVerify = vi.fn()
const mockTestConfig = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission checks the hook and the setup guide make.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({
      hasPermissionClaim: mockHasPermissionClaim,
      hasClaim: () => true,
    }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: mockSuccess }),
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

// The description editor, which jsdom cannot run.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    MarkdownEditor: () => null,
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/markdown'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/markdown')>),
}))

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The create and verify calls, and the connector types the selector offers.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreateConnectionMutation: () => [mockCreate],
      useVerifyTeamsConnectionMutation: () => [mockVerify],
      useGetConnectorsQuery: () => ({
        data: [
          {
            id: ConnectorType.AzureDevOps,
            name: 'Azure DevOps',
            description: 'Boards',
            capabilities: [{ name: 'Work Items', category: 'Work Management' }],
          },
          {
            id: ConnectorType.Teams,
            name: 'Microsoft Teams',
            description: 'Teams',
            capabilities: [
              { name: 'Communication', category: 'Communication' },
            ],
          },
        ],
        isLoading: false,
      }),
      useGetConnectionsQuery: () => ({ data: [], isLoading: false }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/connections-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/connections-api')
    >),
  }),
)

// The Azure DevOps section's Test Configuration call, which these tests never make.
vi.mock(
  import('@/src/store/features/app-integration/azdo-integration-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useTestAzdoConfigurationMutation: () => [mockTestConfig],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/azdo-integration-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/azdo-integration-api')
    >),
  }),
)

const FAKE_PAT = 'FAKE-PAT-NOT-REAL'
const FAKE_SECRET = 'FAKE-SECRET-NOT-REAL'

const resolves = (value: unknown = null) => ({
  unwrap: () => Promise.resolve(value),
})
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

describe('create-connection-form helpers', () => {
  describe('getDiscriminator', () => {
    it.each([
      [ConnectorType.AzureDevOps, 'azure-devops'],
      [ConnectorType.AzureOpenAI, 'azure-openai'],
      [ConnectorType.Entra, 'entra'],
      [ConnectorType.Workday, 'workday'],
      [ConnectorType.Teams, 'teams'],
    ])(
      'gives connector %s the discriminator the API expects',
      (connector, expected) => {
        // Arrange — the JsonDerivedType names on the API's create requests.

        // Act
        const discriminator = getDiscriminator(connector)

        // Assert
        expect(discriminator).toBe(expected)
      },
    )

    it('throws for a connector type with no discriminator', () => {
      // Arrange — a silent fallback would send a request the API cannot read.
      const unknown = 999 as ConnectorType

      // Act
      const act = () => getDiscriminator(unknown)

      // Assert
      expect(act).toThrow(/No request discriminator is registered/)
    })
  })

  describe('buildCreateRequest', () => {
    const azdoValues: CreateConnectionFormValues = {
      name: 'Acme Boards',
      organization: 'acme-org',
      personalAccessToken: FAKE_PAT,
    }

    it('builds a request for Azure DevOps, whose connector type is 0', () => {
      // Arrange
      const connector = ConnectorType.AzureDevOps

      // Act
      const request = buildCreateRequest(connector, azdoValues)

      // Assert
      expect(request).not.toBeNull()
      expect(request?.$type).toBe('azure-devops')
      expect(request?.organization).toBe('acme-org')
    })

    it('returns null when no connector is chosen', () => {
      // Arrange
      const connector = null

      // Act
      const request = buildCreateRequest(connector, azdoValues)

      // Assert
      expect(request).toBeNull()
    })

    it('puts the discriminator first', () => {
      // Arrange
      const connector = ConnectorType.Entra

      // Act
      const request = buildCreateRequest(connector, {
        name: 'Acme Entra',
        tenantId: 'acme-tenant',
      })

      // Assert
      expect(Object.keys(request!)[0]).toBe('$type')
    })

    it('drops partially filled org exclusions', () => {
      // Arrange
      const values: CreateConnectionFormValues = {
        name: 'Acme Workday',
        orgExclusions: [
          { organizationTypeId: 'cost-center', organizationReference: 'CC-1' },
          { organizationTypeId: 'cost-center', organizationReference: ' ' },
        ],
      }

      // Act
      const request = buildCreateRequest(ConnectorType.Workday, values)

      // Assert
      expect(request?.orgExclusions).toEqual([
        { organizationTypeId: 'cost-center', organizationReference: 'CC-1' },
      ])
    })
  })
})

const onFormCreate = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <CreateConnectionForm
        onFormCreate={onFormCreate}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const fillAzdoForm = async () => {
  await renderForm()
  await userEvent.click(screen.getByRole('heading', { name: 'Azure DevOps' }))
  await userEvent.type(screen.getByLabelText('Name'), 'Acme Boards')
  await userEvent.type(screen.getByLabelText('Organization'), 'acme-org')
  await userEvent.type(screen.getByLabelText('Personal Access Token'), FAKE_PAT)
}

const fillTeamsForm = async () => {
  await renderForm()
  await userEvent.click(
    screen.getByRole('heading', { name: 'Microsoft Teams' }),
  )
  await userEvent.type(screen.getByLabelText('Name'), 'Ops Teams')
  await userEvent.type(screen.getByLabelText('Tenant ID'), 'tenant-1')
  await userEvent.type(screen.getByLabelText('Client ID'), 'client-1')
  await userEvent.type(screen.getByLabelText('Client Secret'), FAKE_SECRET)
}

const openVerifiedTeamsForm = async () => {
  await fillTeamsForm()
  await userEvent.click(screen.getByRole('button', { name: 'Verify' }))
  expect(
    await screen.findByRole('button', { name: 'Create' }),
  ).toBeInTheDocument()
}

/** Every argument any toast was shown with, as one string. */
const toastText = () =>
  JSON.stringify([...mockError.mock.calls, ...mockSuccess.mock.calls])

describe('CreateConnectionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockCreate.mockReturnValue(resolves('c-1'))
    mockVerify.mockReturnValue(resolves())
  })

  describe('saving', () => {
    it('creates the connection and closes', async () => {
      // Arrange
      await fillAzdoForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      expect(mockCreate).toHaveBeenCalledWith(
        expect.objectContaining({
          $type: 'azure-devops',
          organization: 'acme-org',
          personalAccessToken: FAKE_PAT,
        }),
      )
      expect(onFormCreate).toHaveBeenCalledTimes(1)
    })

    it('marks the field a 422 names and stays open', async () => {
      // Arrange
      mockCreate.mockReturnValue(
        rejects(
          refused({
            status: 422,
            errors: { Organization: ['The organization is not valid.'] },
          }),
        ),
      )
      await fillAzdoForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      expect(
        await screen.findByText('The organization is not valid.'),
      ).toBeInTheDocument()
      expect(mockError).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      )
      expect(onFormCreate).not.toHaveBeenCalled()
    })

    it.each(failedSubmits('An error occurred while creating the connection.'))(
      '%s once and stays open',
      async (_, error, toast) => {
        // Arrange
        mockCreate.mockReturnValue(rejects(error))
        await fillAzdoForm()

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Create' }))

        // Assert
        await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
        expect(mockError).toHaveBeenCalledTimes(1)
        expect(onFormCreate).not.toHaveBeenCalled()
      },
    )

    it('keeps the token the user typed after a failed save, and shows it nowhere else', async () => {
      // Arrange
      mockCreate.mockReturnValue(
        rejects(refused({ status: 500, detail: 'NullReferenceException' })),
      )
      const consoleError = vi.spyOn(console, 'error')
      await fillAzdoForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledTimes(1))
      expect(screen.getByLabelText('Personal Access Token')).toHaveValue(
        FAKE_PAT,
      )
      expect(screen.getByLabelText('Personal Access Token')).toHaveAttribute(
        'type',
        'password',
      )
      expect(toastText()).not.toContain(FAKE_PAT)
      expect(JSON.stringify(consoleError.mock.calls)).not.toContain(FAKE_PAT)
    })

    it('shows a failed Teams save as a toast, not on the verify alert', async () => {
      // Arrange
      mockCreate.mockReturnValue(
        rejects(refused({ status: 400, detail: 'The name is taken.' })),
      )
      await openVerifiedTeamsForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      await waitFor(() =>
        expect(mockError).toHaveBeenCalledWith('The name is taken.'),
      )
      expect(
        screen.queryByText('Connection verification failed'),
      ).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Create' })).toBeInTheDocument()
      expect(screen.getByLabelText('Client Secret')).toHaveValue(FAKE_SECRET)
      expect(mockVerify).toHaveBeenCalledTimes(1)
    })
  })

  describe('Teams verification', () => {
    it('creates the connection without calling verify again', async () => {
      // Arrange
      await openVerifiedTeamsForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      await waitFor(() => expect(mockCreate).toHaveBeenCalledTimes(1))
      expect(mockVerify).toHaveBeenCalledTimes(1)
      expect(mockCreate).toHaveBeenCalledWith(
        expect.objectContaining({
          $type: 'teams',
          name: 'Ops Teams',
          tenantId: 'tenant-1',
          clientId: 'client-1',
          clientSecret: FAKE_SECRET,
        }),
      )
    })

    it('returns to Verify when a credential changes after verification', async () => {
      // Arrange
      await openVerifiedTeamsForm()

      // Act
      await userEvent.type(screen.getByLabelText('Client Secret'), 'x')

      // Assert
      expect(
        await screen.findByRole('button', { name: 'Verify' }),
      ).toBeInTheDocument()
      expect(
        screen.queryByRole('button', { name: 'Create' }),
      ).not.toBeInTheDocument()
    })

    it.each([
      [
        "a 400 shows the server's reason",
        refused({ status: 400, detail: 'Admin consent is missing.' }),
        'Admin consent is missing.',
      ],
      [
        'a 500 shows the fallback, not internal detail',
        refused({ status: 500, detail: 'GraphServiceException at line 12' }),
        'The connection test failed. Confirm admin consent, permissions, and that your Wayd email exists in the tenant.',
      ],
    ])('%s', async (_, error, shown) => {
      // Arrange
      mockVerify.mockReturnValue(rejects(error))
      await fillTeamsForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Verify' }))

      // Assert
      expect(await screen.findByText(shown)).toBeInTheDocument()
      expect(
        screen.queryByText(/GraphServiceException/),
      ).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Verify' })).toBeInTheDocument()
      expect(screen.getByLabelText('Client Secret')).toHaveValue(FAKE_SECRET)
    })

    it('marks the credential a 422 names', async () => {
      // Arrange
      mockVerify.mockReturnValue(
        rejects(
          refused({
            status: 422,
            errors: { TenantId: ['The tenant id must be a GUID.'] },
          }),
        ),
      )
      await fillTeamsForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Verify' }))

      // Assert
      expect(
        await screen.findAllByText('The tenant id must be a GUID.'),
      ).not.toHaveLength(0)
      expect(screen.getByLabelText('Tenant ID')).toHaveAttribute(
        'aria-invalid',
        'true',
      )
    })
  })
})
