import {
  kpiCategoriesActivate,
  kpiCategoriesCreate,
  kpiCategoriesDeactivate,
  kpiCategoriesDelete,
  kpiCategoriesGetCategories,
  kpiCategoriesReorder,
  kpiCategoriesUpdate,
} from '@/src/services/api/kpi-categories'
import {
  kpisAddKpi,
  kpisBackfill,
  kpisChangeCheckpointPlan,
  kpisChangeMeasurement,
  kpisChangeSource,
  kpisClose,
  kpisCorrectMeasurement,
  kpisGetClosed,
  kpisGetKpi,
  kpisGetMetrics,
  kpisGetScorecard,
  kpisGetScorecardHistory,
  kpisRecalculateKpi,
  kpisRecalculateMeasurement,
  kpisRecordMeasurement,
  kpisRemove,
  kpisRemoveMeasurement,
  kpisReopen,
  kpisReorder,
  kpisResetMeasurement,
  kpisUpdateKpi,
} from '@/src/services/api/kpis'
import {
  BackfillKpiRequest,
  ChangeKpiSourceRequest,
  CorrectKpiMeasurementRequest,
  KpiCategoryDto,
  KpiCategoryRequest,
  KpiCheckpointPlanRequest,
  KpiDetailsDto,
  KpiHistoryDto,
  KpiMeasurementRequest,
  KpiMetricDto,
  KpiRecalculation,
  KpiRequest,
  KpiScorecardDto,
  KpiSnapshotRun,
  KpiSummaryDto,
  ObjectIdAndKey,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

/**
 * The kinds of record that can carry KPIs, as the API names them. Each is
 * registered on the server with the rules for who may read and change them.
 */
export const KpiSubjectTypes = {
  Team: 'organization.team',
  Project: 'ppm.project',
  Program: 'ppm.program',
  Portfolio: 'ppm.portfolio',
  StrategicInitiative: 'ppm.strategic-initiative',
} as const

export type KpiSubjectType =
  (typeof KpiSubjectTypes)[keyof typeof KpiSubjectTypes]

/** The record a scorecard belongs to. */
export interface KpiSubject {
  subjectType: KpiSubjectType
  subjectId: string
}

/** One KPI on a record. */
export interface KpiTarget extends KpiSubject {
  kpiId: string
}

/** One measurement on a KPI. */
export interface KpiMeasurementTarget extends KpiTarget {
  measurementId: string
}

const scorecardTag = ({ subjectType, subjectId }: KpiSubject) => ({
  type: QueryTags.KpiScorecard,
  id: `${subjectType}:${subjectId}`,
})

const kpiTag = (kpiId: string) => ({ type: QueryTags.Kpi, id: kpiId })

/** The categories list, which counts the KPIs in each category. */
const categoryListTag = { type: QueryTags.KpiCategory, id: 'LIST' } as const

/**
 * What changing a record's KPIs refreshes: its scorecard and closed list, and
 * its Activity, where every KPI event is filed beside the KPI's own.
 */
const subjectWriteTags = (subject: KpiSubject) => [
  scorecardTag(subject),
  { type: QueryTags.ActivityLog, id: subject.subjectId },
]

const kpiWriteTags = (target: KpiTarget) => [
  ...subjectWriteTags(target),
  kpiTag(target.kpiId),
]

/**
 * What a recalculation refreshes: the KPI and its scorecard once values were
 * replaced, and nothing while a final value waits for confirmation, since
 * nothing changed.
 */
export const recalculationInvalidates = (
  result: KpiRecalculation | undefined,
  target: KpiTarget,
) => (result?.applied ? kpiWriteTags(target) : [])

export const kpisApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getKpiScorecard: builder.query<KpiScorecardDto, KpiSubject>({
      queryFn: ({ subjectType, subjectId }) =>
        fromApi(() => kpisGetScorecard(subjectType, subjectId)),
      providesTags: (result, error, args) => [scorecardTag(args)],
    }),

    getClosedKpis: builder.query<KpiSummaryDto[], KpiSubject>({
      queryFn: ({ subjectType, subjectId }) =>
        fromApi(() => kpisGetClosed(subjectType, subjectId)),
      providesTags: (result, error, args) => [scorecardTag(args)],
    }),

    getKpiScorecardHistory: builder.query<
      KpiHistoryDto[],
      KpiSubject & { closed?: boolean }
    >({
      queryFn: ({ subjectType, subjectId, closed }) =>
        fromApi(() =>
          kpisGetScorecardHistory(subjectType, subjectId, { closed }),
        ),
      providesTags: (result, error, args) => [scorecardTag(args)],
    }),

    // The registry is fixed at startup, so the list never needs refreshing.
    getKpiMetrics: builder.query<KpiMetricDto[], KpiSubjectType>({
      queryFn: (subjectType) => fromApi(() => kpisGetMetrics(subjectType)),
    }),

    getKpi: builder.query<KpiDetailsDto, KpiTarget>({
      queryFn: ({ subjectType, subjectId, kpiId }) =>
        fromApi(() => kpisGetKpi(subjectType, subjectId, kpiId)),
      providesTags: (result, error, args) => [kpiTag(args.kpiId)],
    }),

    addKpi: builder.mutation<
      ObjectIdAndKey,
      KpiSubject & { request: KpiRequest }
    >({
      queryFn: ({ subjectType, subjectId, request }) =>
        fromApi(() => kpisAddKpi(subjectType, subjectId, request)),
      invalidatesTags: unlessRefused((result, args) => [
        ...subjectWriteTags(args),
        categoryListTag,
      ]),
    }),

    // One save for the details and the goal, which the server checks as a whole.
    updateKpi: builder.mutation<null, KpiTarget & { request: KpiRequest }>({
      queryFn: ({ subjectType, subjectId, kpiId, request }) =>
        fromApi(() => kpisUpdateKpi(subjectType, subjectId, kpiId, request)),
      invalidatesTags: unlessRefused((result, args) => [
        ...kpiWriteTags(args),
        categoryListTag,
      ]),
    }),

    closeKpi: builder.mutation<null, KpiTarget>({
      queryFn: ({ subjectType, subjectId, kpiId }) =>
        fromApi(() => kpisClose(subjectType, subjectId, kpiId)),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    reopenKpi: builder.mutation<null, KpiTarget>({
      queryFn: ({ subjectType, subjectId, kpiId }) =>
        fromApi(() => kpisReopen(subjectType, subjectId, kpiId)),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    removeKpi: builder.mutation<null, KpiTarget>({
      queryFn: ({ subjectType, subjectId, kpiId }) =>
        fromApi(() => kpisRemove(subjectType, subjectId, kpiId)),
      // Not the KPI's own tag: the drawer still showing it would refetch a KPI
      // that no longer exists.
      invalidatesTags: unlessRefused((result, args) => [
        ...subjectWriteTags(args),
        categoryListTag,
      ]),
    }),

    reorderKpis: builder.mutation<null, KpiSubject & { kpiIds: string[] }>({
      queryFn: ({ subjectType, subjectId, kpiIds }) =>
        fromApi(() => kpisReorder(subjectType, subjectId, { kpiIds })),
      invalidatesTags: unlessRefused((result, args) => subjectWriteTags(args)),
    }),

    recordKpiMeasurement: builder.mutation<
      string,
      KpiTarget & { request: KpiMeasurementRequest }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, request }) =>
        fromApi(() =>
          kpisRecordMeasurement(subjectType, subjectId, kpiId, request),
        ),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    changeKpiMeasurement: builder.mutation<
      null,
      KpiMeasurementTarget & { request: KpiMeasurementRequest }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, measurementId, request }) =>
        fromApi(() =>
          kpisChangeMeasurement(
            subjectType,
            subjectId,
            kpiId,
            measurementId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    removeKpiMeasurement: builder.mutation<null, KpiMeasurementTarget>({
      queryFn: ({ subjectType, subjectId, kpiId, measurementId }) =>
        fromApi(() =>
          kpisRemoveMeasurement(subjectType, subjectId, kpiId, measurementId),
        ),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    correctKpiMeasurement: builder.mutation<
      null,
      KpiMeasurementTarget & { request: CorrectKpiMeasurementRequest }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, measurementId, request }) =>
        fromApi(() =>
          kpisCorrectMeasurement(
            subjectType,
            subjectId,
            kpiId,
            measurementId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    resetKpiMeasurement: builder.mutation<null, KpiMeasurementTarget>({
      queryFn: ({ subjectType, subjectId, kpiId, measurementId }) =>
        fromApi(() =>
          kpisResetMeasurement(subjectType, subjectId, kpiId, measurementId),
        ),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    // One measurement when measurementId is given, else every computed value.
    // Unconfirmed, it changes nothing when a final value would change: the
    // result lists what would, for the caller to confirm.
    recalculateKpi: builder.mutation<
      KpiRecalculation,
      KpiTarget & { measurementId?: string; confirm: boolean }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, measurementId, confirm }) =>
        fromApi(() =>
          measurementId
            ? kpisRecalculateMeasurement(
                subjectType,
                subjectId,
                kpiId,
                measurementId,
                { confirm },
              )
            : kpisRecalculateKpi(subjectType, subjectId, kpiId, { confirm }),
        ),
      invalidatesTags: unlessRefused((result, args) =>
        recalculationInvalidates(result, args),
      ),
    }),

    // Without a metric, the KPI returns to hand entry and keeps what Wayd
    // computed as history.
    changeKpiSource: builder.mutation<
      KpiSnapshotRun,
      KpiTarget & { request: ChangeKpiSourceRequest }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, request }) =>
        fromApi(() => kpisChangeSource(subjectType, subjectId, kpiId, request)),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    backfillKpi: builder.mutation<
      KpiSnapshotRun,
      KpiTarget & { request: BackfillKpiRequest }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, request }) =>
        fromApi(() => kpisBackfill(subjectType, subjectId, kpiId, request)),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    // The plan changes how the scorecard reads the KPI's health.
    changeKpiCheckpointPlan: builder.mutation<
      null,
      KpiTarget & { request: KpiCheckpointPlanRequest }
    >({
      queryFn: ({ subjectType, subjectId, kpiId, request }) =>
        fromApi(() =>
          kpisChangeCheckpointPlan(subjectType, subjectId, kpiId, request),
        ),
      invalidatesTags: unlessRefused((result, args) => kpiWriteTags(args)),
    }),

    getKpiCategories: builder.query<
      KpiCategoryDto[],
      { includeInactive: boolean }
    >({
      queryFn: ({ includeInactive }) =>
        fromApi(() => kpiCategoriesGetCategories({ includeInactive })),
      providesTags: [categoryListTag],
    }),

    createKpiCategory: builder.mutation<string, KpiCategoryRequest>({
      queryFn: (request) => fromApi(() => kpiCategoriesCreate(request)),
      invalidatesTags: unlessRefused([categoryListTag]),
    }),

    // A category's name and order show on every scorecard that groups by it.
    updateKpiCategory: builder.mutation<
      null,
      { id: string; request: KpiCategoryRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => kpiCategoriesUpdate(id, request)),
      invalidatesTags: unlessRefused([
        categoryListTag,
        QueryTags.KpiScorecard,
        QueryTags.Kpi,
      ]),
    }),

    setKpiCategoryActive: builder.mutation<
      null,
      { id: string; isActive: boolean }
    >({
      queryFn: ({ id, isActive }) =>
        fromApi(() =>
          isActive ? kpiCategoriesActivate(id) : kpiCategoriesDeactivate(id),
        ),
      invalidatesTags: unlessRefused([categoryListTag]),
    }),

    deleteKpiCategory: builder.mutation<null, string>({
      queryFn: (id) => fromApi(() => kpiCategoriesDelete(id)),
      invalidatesTags: unlessRefused([categoryListTag]),
    }),

    reorderKpiCategories: builder.mutation<null, string[]>({
      queryFn: (categoryIds) =>
        fromApi(() => kpiCategoriesReorder({ categoryIds })),
      invalidatesTags: unlessRefused([
        categoryListTag,
        QueryTags.KpiScorecard,
        QueryTags.Kpi,
      ]),
    }),
  }),
})

export const {
  useGetKpiScorecardQuery,
  useGetClosedKpisQuery,
  useGetKpiScorecardHistoryQuery,
  useGetKpiQuery,
  useGetKpiMetricsQuery,
  useAddKpiMutation,
  useUpdateKpiMutation,
  useCloseKpiMutation,
  useReopenKpiMutation,
  useRemoveKpiMutation,
  useReorderKpisMutation,
  useRecordKpiMeasurementMutation,
  useChangeKpiMeasurementMutation,
  useRemoveKpiMeasurementMutation,
  useChangeKpiCheckpointPlanMutation,
  useCorrectKpiMeasurementMutation,
  useResetKpiMeasurementMutation,
  useRecalculateKpiMutation,
  useBackfillKpiMutation,
  useChangeKpiSourceMutation,
  useGetKpiCategoriesQuery,
  useCreateKpiCategoryMutation,
  useUpdateKpiCategoryMutation,
  useSetKpiCategoryActiveMutation,
  useDeleteKpiCategoryMutation,
  useReorderKpiCategoriesMutation,
} = kpisApi
