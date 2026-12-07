import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  AzureDevOpsConnectionDetailsDto,
  AzureOpenAIConnectionDetailsDto,
  ConnectionDetailsDto,
  EntraConnectionDetailsDto,
  UpdateAzureDevOpsConnectionRequest,
  WorkdayConnectionDetailsDto,
} from '@/src/services/api/wayd.schemas'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import EditConnectionForm, {
  buildRequest,
  seedFormValues,
} from './edit-connection-form'

const mockUpdate = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes.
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
vi.mock(
  import('@/src/components/common/markdown'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      MarkdownEditor: () => null,
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/markdown'), unknown>
    > as unknown as Partial<typeof import('@/src/components/common/markdown')>),
  }),
)

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

// The save, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateConnectionMutation: () => [mockUpdate],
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
      useTestAzdoConfigurationMutation: () => [vi.fn()],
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

// The API returns a fixed-width placeholder in place of every stored secret.
const MASK = '********'
const FAKE_PAT = 'FAKE-PAT-NOT-REAL'

const connector = (name: string) => ({ id: 1, name }) as never

const azdoConnection = {
  id: 'a1',
  name: 'Acme Boards',
  description: 'Original',
  connector: connector('Azure DevOps'),
  configuration: { organization: 'acme-org', personalAccessToken: MASK },
} as unknown as AzureDevOpsConnectionDetailsDto

const azureOpenAIConnection = {
  id: 'a2',
  name: 'Acme AI',
  connector: connector('Azure OpenAI'),
  configuration: {
    baseUrl: 'https://ai.acme.example',
    deploymentName: 'acme-deployment',
    apiKey: MASK,
  },
} as unknown as AzureOpenAIConnectionDetailsDto

const entraConnection = {
  id: 'a3',
  name: 'Acme Entra',
  connector: connector('Entra'),
  configuration: {
    tenantId: 'acme-tenant',
    clientId: 'acme-client',
    clientSecret: MASK,
  },
} as unknown as EntraConnectionDetailsDto

const workdayConnection = {
  id: 'a4',
  name: 'Acme Workday',
  connector: connector('Workday'),
  configuration: {
    wsdlUrl: 'https://wd.acme.example/ccx/service/acme_corp/Staffing/v46.1?wsdl',
    isuUsername: 'wayd_isu@acme_corp',
    isuPassword: MASK,
  },
} as unknown as WorkdayConnectionDetailsDto

const cases: {
  label: string
  connection: ConnectionDetailsDto
  secretField: string
  discriminator: string
}[] = [
  {
    label: 'Azure DevOps',
    connection: azdoConnection,
    secretField: 'personalAccessToken',
    discriminator: 'azure-devops',
  },
  {
    label: 'Azure OpenAI',
    connection: azureOpenAIConnection,
    secretField: 'apiKey',
    discriminator: 'azure-openai',
  },
  {
    label: 'Entra',
    connection: entraConnection,
    secretField: 'clientSecret',
    discriminator: 'entra',
  },
  {
    label: 'Workday',
    connection: workdayConnection,
    secretField: 'isuPassword',
    discriminator: 'workday',
  },
]

describe('edit-connection-form', () => {
  describe('seedFormValues', () => {
    it.each(cases)(
      'does not seed the $label secret from the API response',
      ({ connection, secretField }) => {
        // Arrange — seeding would put the mask in the input, which the admin
        // would then submit back as the new credential.

        // Act
        const values = seedFormValues(connection) as unknown as Record<
          string,
          unknown
        >

        // Assert
        expect(values[secretField]).toBeUndefined()
      },
    )

    it('still seeds the non-secret fields', () => {
      // Arrange
      const connection = azdoConnection

      // Act
      const values = seedFormValues(connection)

      // Assert
      expect(values.name).toBe('Acme Boards')
      expect(values.organization).toBe('acme-org')
    })
  })

  describe('buildRequest', () => {
    it.each(cases)(
      'omits the $label secret when the input is left blank',
      ({ connection, secretField }) => {
        // Arrange
        const values = seedFormValues(connection)

        // Act
        const request = buildRequest(connection, values) as unknown as Record<
          string,
          unknown
        >

        // Assert
        expect(request[secretField]).toBeUndefined()
      },
    )

    it.each(cases)(
      'omits the $label secret when the input holds only whitespace',
      ({ connection, secretField }) => {
        // Arrange
        const values = {
          ...seedFormValues(connection),
          [secretField]: '   ',
        }

        // Act
        const request = buildRequest(connection, values) as unknown as Record<
          string,
          unknown
        >

        // Assert
        expect(request[secretField]).toBeUndefined()
      },
    )

    it.each(cases)(
      'sends the $label secret when the admin enters a new one',
      ({ connection, secretField }) => {
        // Arrange
        const values = {
          ...seedFormValues(connection),
          [secretField]: FAKE_PAT,
        }

        // Act
        const request = buildRequest(connection, values) as unknown as Record<
          string,
          unknown
        >

        // Assert
        expect(request[secretField]).toBe(FAKE_PAT)
      },
    )

    it('preserves the non-secret fields it is asked to change', () => {
      // Arrange
      const values = {
        ...seedFormValues(azdoConnection),
        description: 'A new description',
      }

      // Act
      const request = buildRequest(
        azdoConnection,
        values,
      ) as UpdateAzureDevOpsConnectionRequest

      // Assert
      expect(request.description).toBe('A new description')
      expect(request.organization).toBe('acme-org')
    })

    it.each(cases)(
      'puts the $label discriminator first',
      ({ connection, discriminator }) => {
        // Arrange — the API reads the discriminator only from the first property.
        const values = seedFormValues(connection)

        // Act
        const request = buildRequest(connection, values) as unknown as Record<
          string,
          unknown
        >

        // Assert
        expect(Object.keys(request)[0]).toBe('$type')
        expect(request.$type).toBe(discriminator)
      },
    )

    it('returns null for a connector with no registered edit shape', () => {
      // Arrange
      const unknown = {
        ...azdoConnection,
        connector: connector('Nonexistent'),
      } as ConnectionDetailsDto

      // Act
      const request = buildRequest(unknown, seedFormValues(unknown))

      // Assert
      expect(request).toBeNull()
    })
  })
})

describe('EditConnectionForm', () => {
  const onFormUpdate = vi.fn()

  const renderForm = async (connection = azdoConnection) =>
    await act(async () =>
      render(
        <EditConnectionForm
          id={connection.id}
          connection={connection}
          onFormUpdate={onFormUpdate}
          onFormCancel={vi.fn()}
        />,
      ),
    )

  const save = () => userEvent.click(screen.getByRole('button', { name: 'Save' }))

  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('saves the connection and closes', async () => {
    // Arrange
    await renderForm()
    await userEvent.type(screen.getByLabelText('Personal Access Token'), FAKE_PAT)

    // Act
    await save()

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({
        $type: 'azure-devops',
        id: 'a1',
        organization: 'acme-org',
        personalAccessToken: FAKE_PAT,
      }),
    )
    expect(mockSuccess).toHaveBeenCalledWith('Successfully updated connection.')
    expect(onFormUpdate).toHaveBeenCalledTimes(1)
  })

  it('marks the field a 422 names and stays open', async () => {
    // Arrange
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Organization: ['The organization is not valid.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('The organization is not valid.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormUpdate).not.toHaveBeenCalled()
  })

  it.each(failedSubmits('An error occurred while editing the connection.'))(
    '%s once and stays open',
    async (_, error, toast) => {
      // Arrange
      mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await save()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormUpdate).not.toHaveBeenCalled()
    },
  )

  it('keeps what the user typed when a failed save refetches the connection', async () => {
    // Arrange — a 500 invalidates the connection, and the page passes the
    // refetched copy back in.
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(refused({ status: 500, detail: 'Timeout expired.' })),
    })
    const consoleError = vi.spyOn(console, 'error')
    const { rerender } = await renderForm()
    const name = screen.getByLabelText('Name')
    await userEvent.clear(name)
    await userEvent.type(name, 'Renamed Boards')
    await userEvent.type(screen.getByLabelText('Personal Access Token'), FAKE_PAT)
    await save()
    await waitFor(() => expect(mockError).toHaveBeenCalledTimes(1))

    // Act
    await act(async () =>
      rerender(
        <EditConnectionForm
          id="a1"
          connection={{ ...azdoConnection, name: 'Acme Boards (refetched)' }}
          onFormUpdate={onFormUpdate}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Assert
    expect(screen.getByLabelText('Name')).toHaveValue('Renamed Boards')
    expect(screen.getByLabelText('Personal Access Token')).toHaveValue(FAKE_PAT)
    expect(screen.getByLabelText('Personal Access Token')).toHaveAttribute(
      'type',
      'password',
    )
    expect(JSON.stringify(mockError.mock.calls)).not.toContain(FAKE_PAT)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(JSON.stringify(consoleError.mock.calls)).not.toContain(FAKE_PAT)
  })

  it('never puts the stored secret in its field', async () => {
    // Arrange
    const connection = azdoConnection

    // Act
    await renderForm(connection)

    // Assert
    expect(screen.getByLabelText('Personal Access Token')).toHaveValue('')
    expect(screen.queryByDisplayValue(MASK)).not.toBeInTheDocument()
  })
})
