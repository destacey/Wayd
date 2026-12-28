import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { accessElevationsApi } from './access-elevations-api'
import { rolesApi } from './roles-api'
import { usersApi } from './users-api'

const getActive = vi.fn()

// The generated admin access client, so its calls can be counted.
vi.mock(
  import('@/src/services/api/access-elevations'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      accessElevationsGetActive: (...args: unknown[]) => getActive(...args),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/services/api/access-elevations'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/services/api/access-elevations')
    >),
  }),
)

// The user and role changes that can end someone's admin access, all accepted.
vi.mock(import('@/src/services/api/users'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    usersDeactivateUser: () => Promise.resolve(null),
    usersManageUserRoles: () => Promise.resolve(null),
    usersManageRoleUsers: () => Promise.resolve(null),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/users'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/users')>),
}))
vi.mock(import('@/src/services/api/roles'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    rolesUpdatePermissions: () => Promise.resolve(null),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/roles'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/roles')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const change = {
  'deactivating a user': (store: ReturnType<typeof createStore>) =>
    store.dispatch(usersApi.endpoints.deactivateUser.initiate('u-1')),
  "changing a user's roles": (store: ReturnType<typeof createStore>) =>
    store.dispatch(
      usersApi.endpoints.manageUserRoles.initiate({
        userId: 'u-1',
        roleNames: [],
      }),
    ),
  "changing a role's members": (store: ReturnType<typeof createStore>) =>
    store.dispatch(
      usersApi.endpoints.manageRoleUsers.initiate({
        roleId: 'r-1',
        userIdsToAdd: [],
        userIdsToRemove: ['u-1'],
      }),
    ),
  "changing a role's permissions": (store: ReturnType<typeof createStore>) =>
    store.dispatch(
      rolesApi.endpoints.updatePermissions.initiate({
        roleId: 'r-1',
        permissions: [],
      }),
    ),
}

describe('accessElevationsApi', () => {
  it.each(Object.keys(change) as (keyof typeof change)[])(
    'reloads who has admin access on after %s, which can end it',
    async (name) => {
      // Arrange
      vi.clearAllMocks()
      getActive.mockResolvedValue([])
      const store = createStore()
      const active = store.dispatch(
        accessElevationsApi.endpoints.getActiveElevations.initiate(),
      )
      await active
      getActive.mockClear()

      // Act
      await change[name](store)
      await flush()

      // Assert
      expect(getActive).toHaveBeenCalledTimes(1)
      active.unsubscribe()
    },
  )
})
