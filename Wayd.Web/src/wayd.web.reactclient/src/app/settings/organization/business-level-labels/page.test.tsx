import { act, render, screen } from '@testing-library/react'
import BusinessLevelLabelsPage from './page'

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasClaim: () => true, hasPermissionClaim: () => true }),
}))
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))
vi.mock('next/navigation', () => ({
  notFound: () => {
    throw new Error('NEXT_NOT_FOUND')
  },
}))

let mockFlagOn = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: () => ({ isEnabled: mockFlagOn, isLoading: false }),
}))

const mockQuery = vi.hoisted(() => vi.fn())
vi.mock(
  import('@/src/store/features/organizations/business-organizations-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetBusinessOrganizationLevelLabelsQuery: mockQuery,
    useReorderBusinessOrganizationLevelLabelsMutation: (() => [
      vi.fn(),
    ]) as never,
    useSetBusinessOrganizationLevelLabelActiveMutation: (() => [
      vi.fn(),
    ]) as never,
    useDeleteBusinessOrganizationLevelLabelMutation: (() => [vi.fn()]) as never,
  }),
)

const renderPage = () =>
  act(async () => {
    render(<BusinessLevelLabelsPage />)
  })

describe('BusinessLevelLabelsPage', () => {
  beforeEach(() => {
    mockQuery.mockReset()
    mockFlagOn = true
  })

  it('is not found when the feature is off', async () => {
    // Arrange
    mockFlagOn = false
    vi.spyOn(console, 'error').mockImplementation(() => {})

    // Act / Assert
    await expect(renderPage()).rejects.toThrow('NEXT_NOT_FOUND')
    expect(mockQuery).not.toHaveBeenCalled()
  })

  it('lists the labels, inactive ones included', async () => {
    // Arrange
    mockQuery.mockReturnValue({
      data: [
        {
          id: 'label-1',
          name: 'Division',
          order: 0,
          isActive: false,
          organizationCount: 4,
        },
      ],
      isLoading: false,
      refetch: vi.fn(),
    })

    // Act
    await renderPage()

    // Assert
    expect(mockQuery).toHaveBeenCalledWith({ includeInactive: true })
    expect(screen.getByText('Division')).toBeInTheDocument()
  })

  it('offers a retry when the labels fail to load', async () => {
    // Arrange
    mockQuery.mockReturnValue({
      error: new Error('offline'),
      isLoading: false,
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })
})
