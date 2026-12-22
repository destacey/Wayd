import {
  metricsGetMetricSet,
  metricsGetMetricValues,
  metricsResetMetricSet,
  metricsSaveMetricSet,
} from '@/src/services/api/metrics'
import {
  MetricSetDto,
  MetricValueDto,
  SaveMetricSetRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

/**
 * The kinds of record that can carry a metric set, as the API names them.
 * Only teams do so far.
 */
export const MetricSubjectTypes = {
  Team: 'organization.team',
} as const

export type MetricSubjectType =
  (typeof MetricSubjectTypes)[keyof typeof MetricSubjectTypes]

/** The record a metric set belongs to. */
export interface MetricSubject {
  subjectType: MetricSubjectType
  subjectId: string
}

const subjectKey = ({ subjectType, subjectId }: MetricSubject) =>
  `${subjectType}:${subjectId}`

/**
 * What changing a record's metric set refreshes: the set, its values, which
 * are computed as the set reads them, and the record's Activity, where every
 * change is filed.
 */
const writeTags = (subject: MetricSubject) => [
  { type: QueryTags.MetricSet, id: subjectKey(subject) },
  { type: QueryTags.MetricValues, id: subjectKey(subject) },
  { type: QueryTags.ActivityLog, id: subject.subjectId },
]

/**
 * What a team's set is worked out from besides its own row: its operating
 * model, whose methodology chooses the default set and decides what applies,
 * and the organization's default sets.
 */
const teamSetInputs = (teamId: string) => [
  { type: QueryTags.TeamOperatingModel, id: teamId },
  { type: QueryTags.SystemSettings, id: 'team-metric-defaults' },
]

/**
 * What a team's values are computed from besides its set: its sprints and
 * their scope, and the settings that size and place them, as the sprint
 * metrics report lists them.
 */
const teamValueInputs = (teamId: string) => [
  ...teamSetInputs(teamId),
  QueryTags.TeamSprint,
  { type: QueryTags.TeamSprint, id: teamId },
  QueryTags.SprintScope,
  { type: QueryTags.SystemSettings, id: 'sprint-metrics' },
  { type: QueryTags.SystemSettings, id: 'general' },
  { type: QueryTags.SystemSettings, id: 'scheduling' },
]

export const metricsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getMetricSet: builder.query<MetricSetDto, MetricSubject>({
      queryFn: ({ subjectType, subjectId }) =>
        fromApi(() => metricsGetMetricSet(subjectType, subjectId)),
      providesTags: (_result, _error, subject) => [
        { type: QueryTags.MetricSet, id: subjectKey(subject) },
        ...(subject.subjectType === MetricSubjectTypes.Team
          ? teamSetInputs(subject.subjectId)
          : []),
      ],
    }),
    getMetricValues: builder.query<MetricValueDto[], MetricSubject>({
      queryFn: ({ subjectType, subjectId }) =>
        fromApi(() => metricsGetMetricValues(subjectType, subjectId)),
      providesTags: (_result, _error, subject) => [
        { type: QueryTags.MetricValues, id: subjectKey(subject) },
        ...(subject.subjectType === MetricSubjectTypes.Team
          ? teamValueInputs(subject.subjectId)
          : []),
      ],
    }),
    saveMetricSet: builder.mutation<
      void,
      MetricSubject & { request: SaveMetricSetRequest }
    >({
      queryFn: ({ subjectType, subjectId, request }) =>
        fromApi(() => metricsSaveMetricSet(subjectType, subjectId, request)),
      invalidatesTags: unlessRefused((_result, arg: MetricSubject) =>
        writeTags(arg),
      ),
    }),
    resetMetricSet: builder.mutation<void, MetricSubject>({
      queryFn: ({ subjectType, subjectId }) =>
        fromApi(() => metricsResetMetricSet(subjectType, subjectId)),
      invalidatesTags: unlessRefused((_result, arg: MetricSubject) =>
        writeTags(arg),
      ),
    }),
  }),
})

export const {
  useGetMetricSetQuery,
  useGetMetricValuesQuery,
  useSaveMetricSetMutation,
  useResetMetricSetMutation,
} = metricsApi
