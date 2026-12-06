import { act, render } from '@testing-library/react'
import type { ItemType, MenuItemType } from 'antd/es/menu/interface'
import { ConnectionInitResult } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import { workdayDetailEntry } from './index'

const mockInit = vi.fn()
const mockReload = vi.fn()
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

// The probe, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useInitConnectionMutation: () => [mockInit],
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

const probeReturns = (result: Partial<ConnectionInitResult>) =>
  mockInit.mockReturnValue({
    unwrap: () =>
      Promise.resolve({
        isValid: false,
        workersProbed: 0,
        missingRequiredFields: [],
        ...result,
      }),
  })

const probeItem = () => {
  const ExtraActions = workdayDetailEntry.ExtraActions!
  const setItems = vi.fn<(items: ItemType[]) => void>()
  render(
    <ExtraActions
      ctx={{
        connectionId: 'connection-1',
        connection: {} as never,
        reload: mockReload,
        canUpdate: true,
      }}
      setItems={setItems}
    />,
  )
  const items = setItems.mock.lastCall![0]
  return items.find((item) => item?.key === 'test-connection') as MenuItemType
}

const runProbe = async () => {
  const item = probeItem()
  await act(async () => {
    item.onClick!({} as never)
  })
}

describe('Workday connection detail', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('reports a valid connection and reloads it', async () => {
    // Arrange
    probeReturns({ isValid: true, workersProbed: 3 })

    // Act
    await runProbe()

    // Assert
    expect(mockInit).toHaveBeenCalledWith('connection-1')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Connection validated — probed 3 worker(s).',
    )
    expect(mockError).not.toHaveBeenCalled()
    expect(mockReload).toHaveBeenCalledTimes(1)
  })

  it.each([
    [
      'a failed sign-in',
      { authError: 'The password is wrong.' },
      'Authentication failed: The password is wrong.',
    ],
    [
      'missing fields',
      { missingRequiredFields: ['Tenant', 'Username'] },
      'Configuration is invalid (2 missing field(s)). See the connection details for specifics.',
    ],
  ])('reports %s the probe found and reloads', async (_, result, toast) => {
    // Arrange
    probeReturns(result)

    // Act
    await runProbe()

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(mockReload).toHaveBeenCalledTimes(1)
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({
        status: 400,
        detail: "The 'Workday' connector does not support an init probe.",
      }),
      "The 'Workday' connector does not support an init probe.",
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'SoapException' }),
      'Failed to run the Workday connection probe.',
    ],
  ])('%s once when the probe cannot run', async (_, error, toast) => {
    // Arrange
    mockInit.mockReturnValue({ unwrap: () => Promise.reject(error) })

    // Act
    await runProbe()

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(mockReload).not.toHaveBeenCalled()
  })
})
