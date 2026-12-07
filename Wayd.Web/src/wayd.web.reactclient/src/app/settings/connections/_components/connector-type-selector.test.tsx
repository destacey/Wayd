import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import { ConnectorTypeSelector } from './connector-type-selector'

const mockRefetch = vi.fn()
let mockConnectorsQuery: {
  data?: unknown[]
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}

// The connector types and existing connections, so their loads can fail.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetConnectorsQuery: () => ({
        ...mockConnectorsQuery,
        refetch: mockRefetch,
      }),
      useGetConnectionsQuery: () => ({ data: [] }),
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

const renderSelector = async () =>
  await act(async () => render(<ConnectorTypeSelector onSelect={vi.fn()} />))

describe('ConnectorTypeSelector', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockConnectorsQuery = {
      data: [
        {
          id: 0,
          name: 'Azure DevOps',
          capabilities: [{ name: 'Work Items', category: 'Work Management' }],
        },
      ],
      isLoading: false,
      isFetching: false,
    }
  })

  it('offers the connector types', async () => {
    // Arrange — one type loaded.

    // Act
    await renderSelector()

    // Assert
    expect(
      screen.getByRole('heading', { name: 'Azure DevOps' }),
    ).toBeInTheDocument()
  })

  it('offers Retry when the connector types fail to load', async () => {
    // Arrange
    mockConnectorsQuery = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    await renderSelector()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(
      screen.getByText('Failed to load the connector types.'),
    ).toBeInTheDocument()
  })

  it('shows the skeleton while a retry runs', async () => {
    // Arrange
    mockConnectorsQuery = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: true,
    }

    // Act
    await renderSelector()

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
    expect(screen.getByText('Select Connector Type')).toBeInTheDocument()
  })
})
