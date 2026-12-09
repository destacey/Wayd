import { authGetProviders } from '@/src/services/api/auth'
import { AuthProvidersResponse } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'

/**
 * Which authentication providers are enabled on this deployment, for the login
 * page's sign-in options. Anonymous. Admins can add, remove or disable
 * providers at runtime in Settings, so keep the default cache lifetime.
 */
export const authProvidersApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getAuthProviders: builder.query<AuthProvidersResponse, void>({
      queryFn: () => fromApi(() => authGetProviders()),
    }),
  }),
})

export const { useGetAuthProvidersQuery } = authProvidersApi
