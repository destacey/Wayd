import { apiSlice } from '../apiSlice'
import {
  CreateStrategicThemeRequest,
  ObjectIdAndKey,
  StrategicThemeDetailsDto,
  StrategicThemeListDto,
  UpdateStrategicThemeRequest,
  PagedResponseOfActivityLogDto,
  StrategicThemeState,
} from '@/src/services/api/wayd.schemas'
import {
  strategicThemesActivate,
  strategicThemesArchive,
  strategicThemesCreate,
  strategicThemesDelete,
  strategicThemesGetActivities,
  strategicThemesGetStateOptions,
  strategicThemesGetStrategicTheme,
  strategicThemesGetStrategicThemeOptions,
  strategicThemesGetStrategicThemes,
  strategicThemesUpdate,
} from '@/src/services/api/strategic-themes'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { OptionModel } from '@/src/components/types'
import type { BaseOptionType } from 'antd/es/select'

export const strategicThemesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getStrategicThemes: builder.query<
      StrategicThemeListDto[],
      { state?: StrategicThemeState[] } | undefined
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          strategicThemesGetStrategicThemes({
            state:
              (request?.state?.length ?? 0) > 0 ? request!.state : undefined,
          }),
        ),
      providesTags: () => [{ type: QueryTags.StrategicTheme, id: 'LIST' }],
    }),
    getStrategicTheme: builder.query<StrategicThemeDetailsDto, number>({
      queryFn: (key) =>
        fromApi(() => strategicThemesGetStrategicTheme(key.toString())),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StrategicTheme, id: arg },
      ],
    }),
    createStrategicTheme: builder.mutation<
      ObjectIdAndKey,
      CreateStrategicThemeRequest
    >({
      queryFn: (request) => fromApi(() => strategicThemesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.StrategicTheme, id: 'LIST' },
      ]),
    }),
    updateStrategicTheme: builder.mutation<
      void,
      { request: UpdateStrategicThemeRequest; cacheKey: number }
    >({
      queryFn: ({ request }) =>
        fromApi(() => strategicThemesUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, { cacheKey }) => [
        { type: QueryTags.StrategicTheme, id: 'LIST' },
        { type: QueryTags.StrategicTheme, id: cacheKey },
      ]),
    }),
    activateStrategicTheme: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => strategicThemesActivate(id)),
      invalidatesTags: unlessRefused((result, { cacheKey }) => [
        { type: QueryTags.StrategicTheme, id: 'LIST' },
        { type: QueryTags.StrategicTheme, id: cacheKey },
      ]),
    }),
    archiveStrategicTheme: builder.mutation<
      void,
      { id: string; cacheKey: number }
    >({
      queryFn: ({ id }) => fromApi(() => strategicThemesArchive(id)),
      invalidatesTags: unlessRefused((result, { cacheKey }) => [
        { type: QueryTags.StrategicTheme, id: 'LIST' },
        { type: QueryTags.StrategicTheme, id: cacheKey },
      ]),
    }),
    deleteStrategicTheme: builder.mutation<
      void,
      { strategicThemeId: string; cacheKey: number }
    >({
      queryFn: ({ strategicThemeId }) =>
        fromApi(() => strategicThemesDelete(strategicThemeId)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.StrategicTheme, id: 'LIST' },
      ]),
    }),
    getStateOptions: builder.query<OptionModel<StrategicThemeState>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const states = await strategicThemesGetStateOptions()
          return states
            .sort((a, b) => a.order - b.order)
            .map((s): OptionModel<StrategicThemeState> => ({
              value: s.code,
              label: s.name,
            }))
        }),
      providesTags: () => [QueryTags.StrategicThemState],
    }),
    getStrategicThemeOptions: builder.query<
      BaseOptionType[],
      boolean | undefined
    >({
      queryFn: (includeArchived = false) =>
        fromApi(async () => {
          const themes = await strategicThemesGetStrategicThemeOptions({
            includeArchived: includeArchived,
          })
          return themes
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((category): BaseOptionType => ({
              label: category.name,
              value: category.id,
            }))
        }),
    }),

    getStrategicThemeActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          strategicThemesGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetStrategicThemesQuery,
  useGetStrategicThemeQuery,
  useCreateStrategicThemeMutation,
  useUpdateStrategicThemeMutation,
  useActivateStrategicThemeMutation,
  useArchiveStrategicThemeMutation,
  useDeleteStrategicThemeMutation,
  useGetStateOptionsQuery,
  useGetStrategicThemeOptionsQuery,
  useGetStrategicThemeActivitiesQuery,
  useLazyGetStrategicThemeActivitiesQuery,
} = strategicThemesApi
