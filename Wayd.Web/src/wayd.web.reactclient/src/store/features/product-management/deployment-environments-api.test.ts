import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { deploymentEnvironmentsApi } from './deployment-environments-api'
import { deploymentsApi } from './deployments-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getEnvironments = vi.fn()
const updateEnvironment = vi.fn()
const deleteEnvironment = vi.fn()
const getDeployment = vi.fn()
const getDeployments = vi.fn()

vi.mock(
  import('@/src/services/api/deployment-environments'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    deploymentEnvironmentsGetDeploymentEnvironments: (...args: unknown[]) =>
      getEnvironments(...args),
    deploymentEnvironmentsUpdate: (...args: unknown[]) =>
      updateEnvironment(...args),
    deploymentEnvironmentsDelete: (...args: unknown[]) =>
      deleteEnvironment(...args),
  }),
)

vi.mock(import('@/src/services/api/deployments'), async (importOriginal) => ({
  ...(await importOriginal()),
  deploymentsGetDeployment: (...args: unknown[]) => getDeployment(...args),
  deploymentsGetDeployments: (...args: unknown[]) => getDeployments(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const ID = '11111111-1111-1111-1111-111111111111'

describe('deploymentEnvironmentsApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getEnvironments.mockResolvedValue([])
    getDeployment.mockResolvedValue({ id: 'deployment-1', key: 12 })
    getDeployments.mockResolvedValue([])
  })

  describe('updateDeploymentEnvironment', () => {
    it.each([
      ['refetches them after a change', undefined, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])(
      'renames the environment on the list and each deployment: %s',
      async (_, failure, refetches) => {
        // Arrange
        if (failure) updateEnvironment.mockRejectedValue(failure)
        else updateEnvironment.mockResolvedValue(null)
        const store = createStore()
        await store.dispatch(
          deploymentEnvironmentsApi.endpoints.getDeploymentEnvironments.initiate(
            undefined,
          ),
        )
        await store.dispatch(
          deploymentsApi.endpoints.getDeployment.initiate('12'),
        )
        getEnvironments.mockClear()
        getDeployment.mockClear()

        // Act
        await store.dispatch(
          deploymentEnvironmentsApi.endpoints.updateDeploymentEnvironment.initiate(
            { id: ID, request: {} as never },
          ),
        )
        await flush()

        // Assert
        expect(updateEnvironment).toHaveBeenCalledTimes(1)
        expect(getEnvironments).toHaveBeenCalledTimes(refetches)
        expect(getDeployment).toHaveBeenCalledTimes(refetches)
      },
    )
  })

  describe('deleteDeploymentEnvironment', () => {
    it.each([
      ['refetches the deployments after a delete', undefined, 1],
      ['refetches nothing after a refusal', refused({ status: 400 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — the delete takes the environment's deployments.
      if (failure) deleteEnvironment.mockRejectedValue(failure)
      else deleteEnvironment.mockResolvedValue(null)
      const store = createStore()
      await store.dispatch(
        deploymentsApi.endpoints.getDeployments.initiate(undefined),
      )
      getDeployments.mockClear()

      // Act
      await store.dispatch(
        deploymentEnvironmentsApi.endpoints.deleteDeploymentEnvironment.initiate(
          ID,
        ),
      )
      await flush()

      // Assert
      expect(deleteEnvironment).toHaveBeenCalledWith(ID)
      expect(getDeployments).toHaveBeenCalledTimes(refetches)
    })
  })
})
