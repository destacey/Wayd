import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'
import {
  GeneralSettingsDto,
  PagedResponseOfActivityLogDto,
  SchedulingSettingsDto,
  KpiMetricsSettingsDto,
  Methodology,
  SetTeamMetricDefaultsRequest,
  SprintMetricsSettingsDto,
  TeamMetricDefaultsDto,
  UpdateGeneralSettingsRequest,
  UpdateKpiMetricsSettingsRequest,
  UpdateProductTagSettingsRequest,
  UpdateSchedulingSettingsRequest,
  UpdateSprintMetricsSettingsRequest,
} from '@/src/services/api/wayd.schemas'
import {
  systemSettingsGetGeneralSettings,
  systemSettingsGetGeneralSettingsActivities,
  systemSettingsGetKpiMetricsSettings,
  systemSettingsGetKpiMetricsSettingsActivities,
  systemSettingsGetProductTagSettingsActivities,
  systemSettingsGetSchedulingSettings,
  systemSettingsGetSchedulingSettingsActivities,
  systemSettingsGetSprintMetricsSettings,
  systemSettingsGetSprintMetricsSettingsActivities,
  systemSettingsGetTeamMetricDefaults,
  systemSettingsGetTeamMetricDefaultsActivities,
  systemSettingsResetTeamMetricDefaults,
  systemSettingsSetTeamMetricDefaults,
  systemSettingsUpdateGeneralSettings,
  systemSettingsUpdateKpiMetricsSettings,
  systemSettingsUpdateProductTagSettings,
  systemSettingsUpdateSchedulingSettings,
  systemSettingsUpdateSprintMetricsSettings,
} from '@/src/services/api/system-settings'
import { ActivityLogQueryArg } from '@/src/components/common/activities'

/** The Activity tag id for the general section; a section is a singleton, so its key is its id. */
export const GENERAL_SETTINGS_ACTIVITY_ID = 'system-settings-general'

/** The Activity tag id for the scheduling section; a section is a singleton, so its key is its id. */
export const SCHEDULING_SETTINGS_ACTIVITY_ID = 'system-settings-scheduling'

/** The Activity tag id for the sprint metrics section. */
export const SPRINT_METRICS_SETTINGS_ACTIVITY_ID =
  'system-settings-sprint-metrics'

/** The Activity tag id for the KPI metrics section. */
export const KPI_METRICS_SETTINGS_ACTIVITY_ID = 'system-settings-kpi-metrics'

/** The Activity tag id for the product tags section. */
export const PRODUCT_TAG_SETTINGS_ACTIVITY_ID = 'system-settings-product-tags'

/** The Activity tag id for the default team metric sets section. */
export const TEAM_METRIC_DEFAULTS_ACTIVITY_ID =
  'system-settings-team-metric-defaults'

export const systemSettingsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getGeneralSettings: builder.query<GeneralSettingsDto, void>({
      queryFn: () => fromApi(() => systemSettingsGetGeneralSettings()),
      providesTags: [{ type: QueryTags.SystemSettings, id: 'general' }],
    }),
    updateGeneralSettings: builder.mutation<void, UpdateGeneralSettingsRequest>(
      {
        queryFn: (request) =>
          fromApi(() => systemSettingsUpdateGeneralSettings(request)),
        invalidatesTags: unlessRefused([
          { type: QueryTags.SystemSettings, id: 'general' },
          { type: QueryTags.ActivityLog, id: GENERAL_SETTINGS_ACTIVITY_ID },
        ]),
      },
    ),
    // Takes the shared activity-log argument so useActivityLog can page it; the id is fixed.
    getGeneralSettingsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ page, pageSize }) =>
        fromApi(() =>
          systemSettingsGetGeneralSettingsActivities({
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: [
        { type: QueryTags.ActivityLog, id: GENERAL_SETTINGS_ACTIVITY_ID },
      ],
    }),
    getSchedulingSettings: builder.query<SchedulingSettingsDto, void>({
      queryFn: () => fromApi(() => systemSettingsGetSchedulingSettings()),
      providesTags: [{ type: QueryTags.SystemSettings, id: 'scheduling' }],
    }),
    updateSchedulingSettings: builder.mutation<
      void,
      UpdateSchedulingSettingsRequest
    >({
      queryFn: (request) =>
        fromApi(() => systemSettingsUpdateSchedulingSettings(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.SystemSettings, id: 'scheduling' },
        { type: QueryTags.ActivityLog, id: SCHEDULING_SETTINGS_ACTIVITY_ID },
        // Which calendar is the default shows on the calendars themselves.
        QueryTags.HolidayCalendar,
      ]),
    }),
    // Takes the shared activity-log argument so useActivityLog can page it; the id is fixed.
    getSchedulingSettingsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ page, pageSize }) =>
        fromApi(() =>
          systemSettingsGetSchedulingSettingsActivities({
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: [
        { type: QueryTags.ActivityLog, id: SCHEDULING_SETTINGS_ACTIVITY_ID },
      ],
    }),
    getSprintMetricsSettings: builder.query<SprintMetricsSettingsDto, void>({
      queryFn: () => fromApi(() => systemSettingsGetSprintMetricsSettings()),
      providesTags: [{ type: QueryTags.SystemSettings, id: 'sprint-metrics' }],
    }),
    updateSprintMetricsSettings: builder.mutation<
      void,
      UpdateSprintMetricsSettingsRequest
    >({
      queryFn: (request) =>
        fromApi(() => systemSettingsUpdateSprintMetricsSettings(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.SystemSettings, id: 'sprint-metrics' },
        {
          type: QueryTags.ActivityLog,
          id: SPRINT_METRICS_SETTINGS_ACTIVITY_ID,
        },
      ]),
    }),
    // Takes the shared activity-log argument so useActivityLog can page it; the id is fixed.
    getSprintMetricsSettingsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ page, pageSize }) =>
        fromApi(() =>
          systemSettingsGetSprintMetricsSettingsActivities({
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: [
        {
          type: QueryTags.ActivityLog,
          id: SPRINT_METRICS_SETTINGS_ACTIVITY_ID,
        },
      ],
    }),
    getKpiMetricsSettings: builder.query<KpiMetricsSettingsDto, void>({
      queryFn: () => fromApi(() => systemSettingsGetKpiMetricsSettings()),
      providesTags: [{ type: QueryTags.SystemSettings, id: 'kpi-metrics' }],
    }),
    updateKpiMetricsSettings: builder.mutation<
      void,
      UpdateKpiMetricsSettingsRequest
    >({
      queryFn: (request) =>
        fromApi(() => systemSettingsUpdateKpiMetricsSettings(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.SystemSettings, id: 'kpi-metrics' },
        { type: QueryTags.ActivityLog, id: KPI_METRICS_SETTINGS_ACTIVITY_ID },
      ]),
    }),
    // Takes the shared activity-log argument so useActivityLog can page it; the id is fixed.
    getKpiMetricsSettingsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ page, pageSize }) =>
        fromApi(() =>
          systemSettingsGetKpiMetricsSettingsActivities({
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: [
        { type: QueryTags.ActivityLog, id: KPI_METRICS_SETTINGS_ACTIVITY_ID },
      ],
    }),
    updateProductTagSettings: builder.mutation<
      void,
      UpdateProductTagSettingsRequest
    >({
      queryFn: (request) =>
        fromApi(() => systemSettingsUpdateProductTagSettings(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.SystemSettings, id: 'product-tags' },
        { type: QueryTags.ActivityLog, id: PRODUCT_TAG_SETTINGS_ACTIVITY_ID },
      ]),
    }),
    // Takes the shared activity-log argument so useActivityLog can page it; the id is fixed.
    getProductTagSettingsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ page, pageSize }) =>
        fromApi(() =>
          systemSettingsGetProductTagSettingsActivities({
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: [
        { type: QueryTags.ActivityLog, id: PRODUCT_TAG_SETTINGS_ACTIVITY_ID },
      ],
    }),
    getTeamMetricDefaults: builder.query<TeamMetricDefaultsDto, void>({
      queryFn: () => fromApi(() => systemSettingsGetTeamMetricDefaults()),
      providesTags: [
        { type: QueryTags.SystemSettings, id: 'team-metric-defaults' },
      ],
    }),
    setTeamMetricDefaults: builder.mutation<
      void,
      { methodology: Methodology; request: SetTeamMetricDefaultsRequest }
    >({
      queryFn: ({ methodology, request }) =>
        fromApi(() =>
          systemSettingsSetTeamMetricDefaults(methodology, request),
        ),
      invalidatesTags: unlessRefused([
        { type: QueryTags.SystemSettings, id: 'team-metric-defaults' },
        { type: QueryTags.ActivityLog, id: TEAM_METRIC_DEFAULTS_ACTIVITY_ID },
      ]),
    }),
    resetTeamMetricDefaults: builder.mutation<void, Methodology>({
      queryFn: (methodology) =>
        fromApi(() => systemSettingsResetTeamMetricDefaults(methodology)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.SystemSettings, id: 'team-metric-defaults' },
        { type: QueryTags.ActivityLog, id: TEAM_METRIC_DEFAULTS_ACTIVITY_ID },
      ]),
    }),
    // Takes the shared activity-log argument so useActivityLog can page it; the id is fixed.
    getTeamMetricDefaultsActivities: builder.query<
      PagedResponseOfActivityLogDto,
      ActivityLogQueryArg
    >({
      queryFn: ({ page, pageSize }) =>
        fromApi(() =>
          systemSettingsGetTeamMetricDefaultsActivities({
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: [
        { type: QueryTags.ActivityLog, id: TEAM_METRIC_DEFAULTS_ACTIVITY_ID },
      ],
    }),
  }),
})

export const {
  useGetGeneralSettingsQuery,
  useUpdateGeneralSettingsMutation,
  useGetGeneralSettingsActivitiesQuery,
  useLazyGetGeneralSettingsActivitiesQuery,
  useGetSprintMetricsSettingsQuery,
  useUpdateSprintMetricsSettingsMutation,
  useGetSprintMetricsSettingsActivitiesQuery,
  useLazyGetSprintMetricsSettingsActivitiesQuery,
  useGetKpiMetricsSettingsQuery,
  useUpdateKpiMetricsSettingsMutation,
  useGetKpiMetricsSettingsActivitiesQuery,
  useLazyGetKpiMetricsSettingsActivitiesQuery,
  useGetTeamMetricDefaultsQuery,
  useSetTeamMetricDefaultsMutation,
  useResetTeamMetricDefaultsMutation,
  useGetTeamMetricDefaultsActivitiesQuery,
  useLazyGetTeamMetricDefaultsActivitiesQuery,
  useGetSchedulingSettingsQuery,
  useUpdateSchedulingSettingsMutation,
  useGetSchedulingSettingsActivitiesQuery,
  useLazyGetSchedulingSettingsActivitiesQuery,
  useUpdateProductTagSettingsMutation,
  useGetProductTagSettingsActivitiesQuery,
  useLazyGetProductTagSettingsActivitiesQuery,
} = systemSettingsApi
