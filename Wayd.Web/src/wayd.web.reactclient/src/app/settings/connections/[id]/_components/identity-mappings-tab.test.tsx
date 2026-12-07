import { useEffect, type ReactNode } from 'react'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ExternalIdentityMappingDto } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import IdentityMappingsTab from './identity-mappings-tab'

const mockUpdate = vi.fn()
const mockRefetch = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockClearMounted = vi.fn()

interface IdentitiesState {
  data?: ExternalIdentityMappingDto[]
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}
let mockIdentities: IdentitiesState

// Every claim granted: the tab only asks for Connections.Update.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasClaim: () => true }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the tab shows.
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

interface StubColumn {
  id?: string
  accessorKey?: string
  cell?: (context: {
    row: { original: ExternalIdentityMappingDto }
    getValue: () => unknown
  }) => ReactNode
}

// A grid that renders every cell of every row, since jsdom gives the real one no height.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      WaydGrid: ({
        columns,
        data,
      }: {
        columns: StubColumn[]
        data?: ExternalIdentityMappingDto[]
      }) => (
        <div>
          {(data ?? []).map((row) => (
            <div key={row.id} data-testid={`row-${row.id}`}>
              {columns.map((column, i) => (
                <span key={column.id ?? column.accessorKey ?? i}>
                  {column.cell?.({
                    row: { original: row },
                    getValue: () =>
                      (row as unknown as Record<string, unknown>)[
                        column.accessorKey ?? ''
                      ],
                  })}
                </span>
              ))}
            </div>
          ))}
        </div>
      ),
      createActionsColumn: ({
        getItems,
      }: {
        getItems: (
          row: ExternalIdentityMappingDto,
        ) => { key: string; label: string; onClick: () => void }[]
      }) => ({
        id: 'actions',
        cell: ({ row }: { row: { original: ExternalIdentityMappingDto } }) =>
          getItems(row.original).map((item) => (
            <button key={item.key} type="button" onClick={item.onClick}>
              {item.label}
            </button>
          )),
      }),
    } satisfies Partial<
      Record<keyof typeof import('@/src/components/common/wayd-grid'), unknown>
    > as unknown as Partial<
      typeof import('@/src/components/common/wayd-grid')
    >),
  }),
)

// The clear dialog, tested on its own; here only whether it is open, and how
// often it mounts.
vi.mock(import('./clear-identity-decision-form'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: function ClearDialog({
      mapping,
    }: {
      mapping: ExternalIdentityMappingDto
    }) {
      useEffect(() => mockClearMounted(), [])
      return <div role="dialog">Clear {mapping.displayName}</div>
    },
  } satisfies Partial<
    Record<keyof typeof import('./clear-identity-decision-form'), unknown>
  > as unknown as Partial<typeof import('./clear-identity-decision-form')>),
}))

// The identities and the save, so their results can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetConnectionIdentitiesQuery: () => ({
        ...mockIdentities,
        refetch: mockRefetch,
      }),
      useUpdateConnectionIdentityMutation: () => [mockUpdate],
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

// The employees an identity can be mapped to.
vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetEmployeeOptionsQuery: () => ({
        data: [{ value: 'e-5', label: 'Grace Hopper' }],
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/organizations/employee-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/organizations/employee-api')
    >),
  }),
)

const identity = (
  overrides: Partial<ExternalIdentityMappingDto>,
): ExternalIdentityMappingDto =>
  ({
    id: 'm-1',
    externalId: 'ext-1',
    displayName: 'Ada Lovelace',
    status: 'Unmapped',
    ...overrides,
  }) as ExternalIdentityMappingDto

const renderTab = async () =>
  await act(async () => render(<IdentityMappingsTab connectionId="c-2" />))

describe('IdentityMappingsTab', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockIdentities = {
      data: [identity({})],
      isLoading: false,
      isFetching: false,
    }
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('ignores an identity', async () => {
    // Arrange
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Ignore' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith({
      connectionId: 'c-2',
      mappingId: 'm-1',
      action: 'Ignore',
      employeeId: undefined,
    })
    expect(mockSuccess).toHaveBeenCalledWith('Ignoring Ada Lovelace.')
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The mapping changed.' }),
      'The mapping changed.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'DbUpdateException' }),
      'An error occurred while updating the identity mapping.',
    ],
  ])('%s once when a change fails', async (_, error, toast) => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const consoleError = vi.spyOn(console, 'error')
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Ignore' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(consoleError).not.toHaveBeenCalled()
    expect(
      screen.getByRole('button', { name: /The last attempt failed/ }),
    ).toBeInTheDocument()
  })

  it('confirms before clearing a decision', async () => {
    // Arrange
    mockIdentities.data = [identity({ status: 'Ignored' })]
    await renderTab()

    // Act
    await userEvent.click(
      screen.getByRole('button', { name: 'Clear decision' }),
    )

    // Assert
    expect(screen.getByRole('dialog')).toHaveTextContent('Clear Ada Lovelace')
    expect(mockUpdate).not.toHaveBeenCalled()
  })

  it('offers Retry when the identities fail to load', async () => {
    // Arrange
    mockIdentities = {
      data: [identity({})],
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    await renderTab()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(screen.queryByTestId('row-m-1')).not.toBeInTheDocument()
  })

  it('keeps the clear dialog open when a reload of the identities fails', async () => {
    // Arrange
    mockIdentities.data = [identity({ status: 'Ignored' })]
    const { rerender } = await renderTab()
    await userEvent.click(
      screen.getByRole('button', { name: 'Clear decision' }),
    )
    mockIdentities = { ...mockIdentities, error: refused({ status: 500 }) }

    // Act
    await act(async () => rerender(<IdentityMappingsTab connectionId="c-2" />))

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.getByRole('dialog')).toHaveTextContent('Clear Ada Lovelace')
    expect(mockClearMounted).toHaveBeenCalledTimes(1)
  })
})
