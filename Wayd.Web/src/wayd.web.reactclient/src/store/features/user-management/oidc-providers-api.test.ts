import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { oidcProvidersApi } from './oidc-providers-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getProvider = vi.fn()
const getProviders = vi.fn()
const update = vi.fn()
const remove = vi.fn()
const getCandidates = vi.fn()

// The generated identity provider client, so each endpoint's calls can be counted.
vi.mock(
  import('@/src/services/api/oidc-providers'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      oidcProvidersGetById: (...args: unknown[]) => getProvider(...args),
      oidcProvidersGetList: (...args: unknown[]) => getProviders(...args),
      oidcProvidersUpdate: (...args: unknown[]) => update(...args),
      oidcProvidersDelete: (...args: unknown[]) => remove(...args),
      oidcProvidersGetMigrationCandidates: (...args: unknown[]) =>
        getCandidates(...args),
    } satisfies Partial<
      Record<keyof typeof import('@/src/services/api/oidc-providers'), unknown>
    > as unknown as Partial<
      typeof import('@/src/services/api/oidc-providers')
    >),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const request = (id: string) => ({
  id,
  displayName: 'Contoso',
  authority: 'https://login.example.com',
  clientId: 'client',
  audience: 'api',
  scopes: [],
  allowedTenantIds: ['t-new'],
  clockSkewSeconds: 60,
  isEnabled: true,
  allowAutoRegistration: false,
})

describe('oidcProvidersApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  describe('updateOidcProvider', () => {
    it("refetches the provider's migration candidates, which depend on its allowed tenants, and no other provider's", async () => {
      // Arrange
      getCandidates.mockResolvedValue([])
      update.mockResolvedValue(null)
      const store = createStore()
      const changed = store.dispatch(
        oidcProvidersApi.endpoints.getTenantMigrationCandidates.initiate({
          providerId: 'p-1',
          sourceTenantId: 't-old',
        }),
      )
      const other = store.dispatch(
        oidcProvidersApi.endpoints.getTenantMigrationCandidates.initiate({
          providerId: 'p-2',
          sourceTenantId: 't-old',
        }),
      )
      await Promise.all([changed, other])
      getCandidates.mockClear()

      // Act
      await store.dispatch(
        oidcProvidersApi.endpoints.updateOidcProvider.initiate(request('p-1')),
      )
      await flush()

      // Assert
      expect(getCandidates).toHaveBeenCalledTimes(1)
      expect(getCandidates.mock.calls[0][0]).toBe('p-1')
      changed.unsubscribe()
      other.unsubscribe()
    })

    it.each([
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      getProvider.mockResolvedValue(request('p-1'))
      update.mockRejectedValue(failure)
      const store = createStore()
      const subscription = store.dispatch(
        oidcProvidersApi.endpoints.getOidcProvider.initiate('p-1'),
      )
      await subscription
      getProvider.mockClear()

      // Act
      await store.dispatch(
        oidcProvidersApi.endpoints.updateOidcProvider.initiate(request('p-1')),
      )
      await flush()

      // Assert
      expect(update).toHaveBeenCalledTimes(1)
      expect(getProvider).toHaveBeenCalledTimes(refetches)
      subscription.unsubscribe()
    })

    it('refetches a provider whose load failed', async () => {
      // Arrange — the failed load has no result to name its id.
      getProvider.mockRejectedValueOnce(refused({ status: 500 }))
      update.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        oidcProvidersApi.endpoints.getOidcProvider.initiate('p-1'),
      )
      await subscription
      getProvider.mockClear()
      getProvider.mockResolvedValue(request('p-1'))

      // Act
      await store.dispatch(
        oidcProvidersApi.endpoints.updateOidcProvider.initiate(request('p-1')),
      )
      await flush()

      // Assert
      expect(getProvider).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    })
  })

  describe('deleteOidcProvider', () => {
    it.each([
      ['refetches the list after a 409', refused({ status: 409 }), 1],
      ['refetches nothing after a 403', refused({ status: 403 }), 0],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — a 409 means users still sign in through it.
      getProviders.mockResolvedValue([])
      remove.mockRejectedValue(failure)
      const store = createStore()
      const subscription = store.dispatch(
        oidcProvidersApi.endpoints.getOidcProviders.initiate(),
      )
      await subscription
      getProviders.mockClear()

      // Act
      const result = await store.dispatch(
        oidcProvidersApi.endpoints.deleteOidcProvider.initiate('p-1'),
      )
      await flush()

      // Assert
      expect(result.error).toBe(failure)
      expect(getProviders).toHaveBeenCalledTimes(refetches)
      subscription.unsubscribe()
    })

    it("refetches the list but not the deleted provider's page", async () => {
      // Arrange
      getProvider.mockResolvedValue({ id: 'p-2', name: 'okta' })
      getProviders.mockResolvedValue([])
      remove.mockResolvedValue(null)
      const store = createStore()
      const providerPage = store.dispatch(
        oidcProvidersApi.endpoints.getOidcProvider.initiate('p-2'),
      )
      const list = store.dispatch(
        oidcProvidersApi.endpoints.getOidcProviders.initiate(),
      )
      await Promise.all([providerPage, list])
      getProvider.mockClear()
      getProviders.mockClear()

      // Act
      await store.dispatch(
        oidcProvidersApi.endpoints.deleteOidcProvider.initiate('p-2'),
      )
      await flush()

      // Assert
      expect(getProviders).toHaveBeenCalledTimes(1)
      expect(getProvider).not.toHaveBeenCalled()
      providerPage.unsubscribe()
      list.unsubscribe()
    })
  })
})
