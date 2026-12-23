import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'
import type {
  ModuleDto,
  PagedResponseOfActivityLogDto,
} from '@/src/services/api/wayd.schemas'
import {
  modulesGetModuleActivities,
  modulesGetModules,
  modulesSetModuleState,
} from '@/src/services/api/modules'
import type { ActivityLogQueryArg } from '@/src/components/common/activities'

export interface SetModuleStateArg {
  name: string
  isEnabled: boolean
}

export const modulesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getModules: builder.query<ModuleDto[], void>({
      queryFn: () => fromApi(() => modulesGetModules()),
      providesTags: [QueryTags.Module],
    }),
    setModuleState: builder.mutation<void, SetModuleStateArg>({
      queryFn: ({ name, isEnabled }) =>
        fromApi(() => modulesSetModuleState(name, { isEnabled })),
      // A module's state decides which flags read as on, what the menus show
      // and its own history, so all of them refetch.
      invalidatesTags: unlessRefused((_result, { name }) => [
        QueryTags.Module,
        QueryTags.FeatureFlag,
        QueryTags.ClientFeatureFlag,
        { type: QueryTags.ActivityLog, id: name },
      ]),
    }),
    // Takes the shared activity-log argument so useActivityLog can page it; idOrKey is the module's key.
    getModuleActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          modulesGetModuleActivities(String(idOrKey), { page, pageSize }),
        ),
      providesTags: (_result, _error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetModulesQuery,
  useSetModuleStateMutation,
  useGetModuleActivitiesQuery,
  useLazyGetModuleActivitiesQuery,
} = modulesApi
