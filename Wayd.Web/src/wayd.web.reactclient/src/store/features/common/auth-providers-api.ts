import { authGetProviders } from '@/src/services/api/auth'
import { AuthProvidersResponse } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'

/**
 * Advertises which authentication providers are enabled on this deployment.
 * Used by the login page to render the right set of login options.
 *
 * Cheap + anonymous on the backend. Not cached aggressively — admins can
 * add/remove/disable providers at runtime via the Settings UI.
 */
export const authProvidersApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getAuthProviders: builder.query<AuthProvidersResponse, void>({
      queryFn: () => fromApi(() => authGetProviders()),
    }),
  }),
})

export const { useGetAuthProvidersQuery } = authProvidersApi
