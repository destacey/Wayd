import { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { notFound } from 'next/navigation'
import { refused } from '@/src/services/api-response-error-test-utils'
import {
  ImportProcessStatus,
  type ImportProcessDto,
} from '@/src/services/api/wayd.schemas'
import { asInstant } from '@/src/utils/instant'
import ImportDetailsPage from './page'

// notFound, so a test can see it was called.
vi.mock(import('next/navigation'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    notFound: vi.fn(),
  } satisfies Partial<
    Record<keyof typeof import('next/navigation'), unknown>
  > as unknown as Partial<typeof import('next/navigation')>),
}))

// The store dispatch the page refreshes imported records with, and the
// document title, neither under test.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    useAppDispatch: () => vi.fn(),
    useDocumentTitle: vi.fn(),
  } satisfies Partial<
    Record<keyof typeof import('@/src/hooks'), unknown>
  > as unknown as Partial<typeof import('@/src/hooks')>),
}))

// The record's frame, reduced to its name, so a test can see the run is shown.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    RecordLayout: ({ record }: { record: { name: string } }) => (
      <h1>{record.name}</h1>
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/record'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/record')>),
}))

// The stop, resume, retry and import actions are tested with their hook.
vi.mock(
  import('../_components/use-import-actions'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    default: () => ({
      handleCancel: vi.fn(),
      handleResume: vi.fn(),
      handleRetryFailed: vi.fn(),
      handleApply: vi.fn(),
    }),
  }),
)

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('./loading'), () => ({
  default: () => <div>Loading the import</div>,
}))

const mockRefetch = vi.fn()
let mockImportQuery: {
  data?: ImportProcessDto
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

// The run's load, whose state each test chooses.
vi.mock(
  import('@/src/store/features/admin/imports-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetImportProcessByIdQuery: () => ({
        isLoading: false,
        isFetching: false,
        ...mockImportQuery,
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

// The page reads its params with use(), which suspends on first render.
const renderPage = async () =>
  await act(async () =>
    render(
      <Suspense fallback={null}>
        <ImportDetailsPage params={Promise.resolve({ id: 'i-1' })} />
      </Suspense>,
    ),
  )

const importProcess = {
  id: 'i-1',
  displayName: 'Employees',
  status: ImportProcessStatus.Succeeded,
  isPreflight: false,
  canManage: false,
  submittedOn: asInstant('2026-12-01T10:00:00Z'),
} satisfies Partial<ImportProcessDto> as ImportProcessDto

const FAILED = 'Failed to load the import'

describe('ImportDetailsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockImportQuery = {}
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockImportQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('shows the skeleton while the run first loads', async () => {
    // Arrange
    mockImportQuery = { isLoading: true, isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the import')).toBeInTheDocument()
  })

  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers Retry when the run fails to load: %s', async (_, error) => {
    // Arrange
    mockImportQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText(FAILED)).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).toBeNull()
    expect(mockRefetch).toHaveBeenCalledTimes(1)
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows the skeleton while a Retry runs', async () => {
    // Arrange — how RTK reports a refetch after a failure
    mockImportQuery = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the import')).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })

  it('keeps the run on screen when a poll fails', async () => {
    // Arrange
    mockImportQuery = {
      data: importProcess,
      error: refused({ status: 500 }),
    }

    // Act
    await renderPage()

    // Assert
    expect(
      screen.getByRole('heading', { name: 'Employees' }),
    ).toBeInTheDocument()
    expect(screen.queryByText(FAILED)).not.toBeInTheDocument()
  })
})
