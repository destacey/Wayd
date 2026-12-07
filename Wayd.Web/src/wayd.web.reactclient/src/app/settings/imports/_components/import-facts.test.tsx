import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import {
  ImportProcessStatus,
  type ImportProcessDto,
} from '@/src/services/api/wayd.schemas'
import { asInstant } from '@/src/utils/instant'
import ImportFacts from './import-facts'

const mockRefetch = vi.fn()
let mockBatch: {
  data?: { items: object[]; totalCount: number }
  error?: unknown
  isLoading: boolean
  isFetching: boolean
}

// The batch's load, whose state each test chooses.
vi.mock(
  import('@/src/store/features/admin/imports-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetImportProcessesQuery: () => ({
        ...mockBatch,
        refetch: mockRefetch,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/imports-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/imports-api')
    >),
  }),
)

const importProcess = {
  id: 'i-1',
  displayName: 'Employees',
  status: ImportProcessStatus.Succeeded,
  submissionGroupId: 'g-1',
  submittedOn: asInstant('2026-12-01T10:00:00Z'),
  totalRowCount: 40,
} satisfies Partial<ImportProcessDto> as ImportProcessDto

const FAILED = 'Could not load the rest of this batch.'

describe('ImportFacts', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockBatch = {
      data: { items: [importProcess], totalCount: 1 },
      isLoading: false,
      isFetching: false,
    }
  })

  it('says when the run was submitted alone', () => {
    // Arrange / Act
    render(<ImportFacts importProcess={importProcess} />)

    // Assert
    expect(
      screen.getByText('No other imports in this batch.'),
    ).toBeInTheDocument()
  })

  it('offers Retry, never an empty batch, when the batch fails to load', async () => {
    // Arrange
    mockBatch = {
      error: refused({ status: 500 }),
      isLoading: false,
      isFetching: false,
    }
    render(<ImportFacts importProcess={importProcess} />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(
      screen.queryByText('No other imports in this batch.'),
    ).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
  })

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange — how RTK reports a refetch after a failure
    mockBatch = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    render(<ImportFacts importProcess={importProcess} />)

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })
})
