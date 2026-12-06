import { act, render } from '@testing-library/react'
import type { ItemType, MenuItemType } from 'antd/es/menu/interface'
import { refused } from '@/src/services/api-response-error-test-utils'
import { teamsDetailEntry } from './index'

const mockTest = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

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

// The communication test, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useTestCommunicationConnectionMutation: () => [
        mockTest,
        { isLoading: false },
      ],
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

const fallback =
  'The connection test failed. Confirm admin consent, permissions, and that your Wayd email exists in the tenant.'

const testItem = () => {
  const ExtraActions = teamsDetailEntry.ExtraActions!
  const setItems = vi.fn<(items: ItemType[]) => void>()
  render(
    <ExtraActions
      ctx={{
        connectionId: 'connection-1',
        connection: {} as never,
        reload: vi.fn(),
        canUpdate: true,
      }}
      setItems={setItems}
    />,
  )
  const items = setItems.mock.lastCall![0]
  return items.find((item) => item?.key === 'test-connection') as MenuItemType
}

describe('Teams connection detail', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('reports a test that was sent', async () => {
    // Arrange
    mockTest.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const item = testItem()

    // Act
    await act(async () => {
      item.onClick!({} as never)
    })

    // Assert
    expect(mockTest).toHaveBeenCalledWith({ id: 'connection-1' })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Connection test sent. Check Teams for a chat named Wayd connection test and your calendar for the test event.',
    )
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    [
      "a 400 shows Microsoft Graph's reason",
      refused({ status: 400, detail: 'Admin consent has not been granted.' }),
      'Admin consent has not been granted.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'ServiceException' }),
      fallback,
    ],
  ])('%s once when the test fails', async (_, error, toast) => {
    // Arrange
    mockTest.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const item = testItem()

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
