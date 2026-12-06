import { act, render, waitFor } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { RowReorderEvent } from '@/src/components/common/wayd-grid'
import type { IntakeRequestTagCategoryDto } from '@/src/services/api/wayd.schemas'
import RequestTagsPage from './page'

let mockCategories: {
  data?: IntakeRequestTagCategoryDto[]
  error?: unknown
  isFetching?: boolean
}
const mockError = vi.fn()
const mockReorder = vi.fn()
let mockOnRowReorder:
  | ((event: RowReorderEvent<IntakeRequestTagCategoryDto>) => Promise<void>)
  | undefined

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetIntakeRequestTagCategoriesQuery: (() => ({
      isLoading: false,
      refetch: vi.fn(),
      ...mockCategories,
    })) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useGetIntakeRequestTagCategoriesQuery,
    useReorderIntakeRequestTagCategoriesMutation: (() => [
      mockReorder,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useReorderIntakeRequestTagCategoriesMutation,
  }),
)

// Only the toast the page shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The grid has its own suite; this keeps the reorder handler the page gives it.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    WaydGrid: ((props: { onRowReorder?: typeof mockOnRowReorder }) => {
      mockOnRowReorder = props.onRowReorder
      return null
    }) as unknown as typeof import('@/src/components/common/wayd-grid').WaydGrid,
  }),
)

// The actions, their dialogs and the free tags have their own suites.
vi.mock(import('./_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  useTagCategoryActions: (() => ({
    getActionItems: () => [],
    dialogs: null,
  })) as unknown as typeof import('./_components').useTagCategoryActions,
  FreeTagsList: (() =>
    null) as unknown as typeof import('./_components').FreeTagsList,
}))

vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
  requireFeatureFlag: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').requireFeatureFlag,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

const category = (id: string) =>
  ({ id, name: id, order: 1, isActive: true }) as IntakeRequestTagCategoryDto

beforeEach(() => {
  vi.clearAllMocks()
  mockCategories = { data: [] }
  mockOnRowReorder = undefined
})

describe('RequestTagsPage', () => {
  it.each([
    [
      'a 500 shows the fallback, not its detail',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while loading the tag categories',
    ],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
  ])('says why the categories failed to load: %s', async (_, error, toast) => {
    // Arrange
    mockCategories = { error }

    // Act
    render(<RequestTagsPage />)

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({
        status: 400,
        detail: 'The order must list every category exactly once.',
      }),
      'The order must list every category exactly once.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while reordering the tag categories',
    ],
  ])('says why a reorder failed: %s', async (_, error, toast) => {
    // Arrange
    mockCategories = { data: [category('a-1'), category('a-2')] }
    mockReorder.mockReturnValue({ unwrap: () => Promise.reject(error) })
    render(<RequestTagsPage />)

    // Act
    await act(() =>
      mockOnRowReorder!({
        orderedData: [category('a-2'), category('a-1')],
      } as RowReorderEvent<IntakeRequestTagCategoryDto>),
    )

    // Assert
    expect(mockReorder).toHaveBeenCalledWith({
      orderedCategoryIds: ['a-2', 'a-1'],
    })
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['while the list reloads', { data: [category('a-1')], isFetching: true }],
    [
      'after a reload failed',
      { data: [category('a-1')], error: refused({ status: 500 }) },
    ],
  ])('offers no reordering %s', (_, state) => {
    // Arrange
    mockCategories = state

    // Act
    render(<RequestTagsPage />)

    // Assert
    expect(mockOnRowReorder).toBeUndefined()
  })
})
