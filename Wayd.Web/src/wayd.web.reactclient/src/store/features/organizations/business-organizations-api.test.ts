// @vitest-environment jsdom
import { configureStore } from '@reduxjs/toolkit'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import { businessOrganizationsApi } from './business-organizations-api'

const { getOrganization, getTree, move, remove } = vi.hoisted(() => ({
  getOrganization: vi.fn(),
  getTree: vi.fn(),
  move: vi.fn(),
  remove: vi.fn(),
}))
vi.mock(
  import('@/src/services/api/business-organizations'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    businessOrganizationsGet: getOrganization,
    businessOrganizationsGetTree: getTree,
    businessOrganizationsMove: move,
    businessOrganizationsDelete: remove,
  }),
)

const { endpoints } = businessOrganizationsApi

const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

/** A store with the tree and three records open, their first loads forgotten. */
const openRecords = async () => {
  const store = configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })
  store.dispatch(endpoints.getBusinessOrganizationTree.initiate(undefined))
  for (const key of ['stores', 'retail', 'wholesale'])
    store.dispatch(endpoints.getBusinessOrganization.initiate(key))
  await flush()
  getOrganization.mockClear()
  getTree.mockClear()
  return store
}

const reloaded = () => getOrganization.mock.calls.map(([id]) => id).sort()

describe('businessOrganizationsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    getOrganization.mockImplementation((id: string) => Promise.resolve({ id }))
    getTree.mockResolvedValue({ organizations: [] })
    move.mockResolvedValue(undefined)
    remove.mockResolvedValue(undefined)
  })

  it('reloads the tree and every open record after a move', async () => {
    // Arrange
    const store = await openRecords()

    // Act
    await store.dispatch(
      endpoints.moveBusinessOrganization.initiate({
        id: 'stores',
        request: { parentId: 'retail', effectiveOn: '2027-01-01' as never },
      }),
    )
    await flush()

    // Assert
    expect(getTree).toHaveBeenCalledTimes(1)
    expect(reloaded()).toEqual(['retail', 'stores', 'wholesale'])
  })

  it('reloads nothing after a move the server refused', async () => {
    // Arrange
    const store = await openRecords()
    move.mockRejectedValue(refused({ status: 400, detail: 'Too deep.' }))

    // Act
    await store.dispatch(
      endpoints.moveBusinessOrganization.initiate({
        id: 'stores',
        request: { parentId: 'retail', effectiveOn: '2027-01-01' as never },
      }),
    )
    await flush()

    // Assert
    expect(getTree).not.toHaveBeenCalled()
    expect(reloaded()).toEqual([])
  })

  it.each([
    ['its parents but not the deleted record', undefined, ['retail']],
    [
      'the record too when someone else changed it first',
      refused({ status: 409 }),
      ['retail', 'stores'],
    ],
  ])('reloads after a delete %s', async (_, error, expected) => {
    // Arrange
    const store = await openRecords()
    if (error) remove.mockRejectedValue(error)

    // Act
    await store.dispatch(
      endpoints.deleteBusinessOrganization.initiate({
        id: 'stores',
        parentIds: ['retail'],
      }),
    )
    await flush()

    // Assert
    expect(getTree).toHaveBeenCalledTimes(1)
    expect(reloaded()).toEqual(expected)
  })
})
