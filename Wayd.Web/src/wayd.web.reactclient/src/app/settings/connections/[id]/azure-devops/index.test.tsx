import { act, render } from '@testing-library/react'
import type { ItemType, MenuItemType } from 'antd/es/menu/interface'
import { ConnectionDetailsDto } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import { azureDevOpsDetailEntry } from '.'

const mockSuccess = vi.fn()
const mockError = vi.fn()
const mockSyncOrganization = vi.fn()

// Only the toasts the menu action shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ success: mockSuccess, error: mockError }),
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

// The refresh, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/azdo-integration-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useSyncAzdoConnectionOrganizationMutation: () => [mockSyncOrganization],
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

const connection = {
  id: 'connection-1',
  connector: { name: 'Azure DevOps' },
  isValidConfiguration: true,
} as unknown as ConnectionDetailsDto

const ExtraActions = azureDevOpsDetailEntry.ExtraActions!

const refreshItem = () => {
  const setItems = vi.fn<(items: ItemType[]) => void>()
  render(
    <ExtraActions
      ctx={{
        connectionId: 'connection-1',
        connection,
        reload: vi.fn(),
        canUpdate: true,
      }}
      setItems={setItems}
    />,
  )
  const items = setItems.mock.lastCall![0]
  return items.find((item) => item?.key === 'sync-organization') as MenuItemType
}

describe('Azure DevOps extra actions', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('confirms a successful Refresh Projects', async () => {
    // Arrange
    mockSyncOrganization.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
    const item = refreshItem()

    // Act
    await act(async () => {
      item.onClick!({} as never)
    })

    // Assert
    expect(mockSyncOrganization).toHaveBeenCalledWith('connection-1')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Refreshed the projects from Azure DevOps.',
    )
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    [
      "a 400 shows Azure DevOps's reason",
      refused({ status: 400, detail: 'The token has expired.' }),
      'The token has expired.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'HttpRequestException' }),
      'Failed to refresh the projects.',
    ],
  ])('%s once when Refresh Projects fails', async (_, error, toast) => {
    // Arrange
    mockSyncOrganization.mockReturnValue({
      unwrap: () => Promise.reject(error),
    })
    const item = refreshItem()

    // Act
    await act(async () => {
      item.onClick!({} as never)
    })

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
  })
})
