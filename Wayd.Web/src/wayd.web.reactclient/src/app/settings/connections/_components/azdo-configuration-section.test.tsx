import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Form } from 'antd'
import { refused } from '@/src/services/api-response-error-test-utils'
import { AzureDevOpsConfigurationSection } from './azdo-configuration-section'

const mockTestConfig = vi.fn()

// The Test Configuration call, so its result can be chosen.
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

/**
 * The section in a form that starts filled in: under jsdom `Form.useWatch`
 * reads initial values but does not refire after typing, so the button stays
 * disabled for typed ones.
 */
const Section = () => {
  const [form] = Form.useForm()
  return (
    <Form
      form={form}
      initialValues={{
        organization: 'acme-org',
        personalAccessToken: FAKE_PAT,
      }}
    >
      <AzureDevOpsConfigurationSection form={form} mode="create" />
    </Form>
  )
}

describe('AzureDevOpsConfigurationSection', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it.each([
    ['reports a success', null, 'Successfully tested configuration.'],
    [
      "reports a 400 with Azure DevOps's reason",
      refused({ status: 400, detail: 'The token has expired.' }),
      'The token has expired.',
    ],
    [
      'reports a 500 with the fallback, not internal detail',
      refused({ status: 500, detail: 'HttpRequestException at line 40' }),
      'Failed to test configuration.',
    ],
  ])('%s', async (_, error, shown) => {
    // Arrange
    mockTestConfig.mockReturnValue({
      unwrap: () => (error ? Promise.reject(error) : Promise.resolve(null)),
    })
    await act(async () => render(<Section />))

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Test Configuration' }),
    )

    // Assert
    expect(await screen.findByText(shown)).toBeInTheDocument()
    expect(mockTestConfig).toHaveBeenCalledWith({
      organization: 'acme-org',
      personalAccessToken: FAKE_PAT,
    })
    expect(screen.queryByText(/HttpRequestException/)).not.toBeInTheDocument()
    expect(screen.getByLabelText('Personal Access Token')).toHaveValue(FAKE_PAT)
  })
})
