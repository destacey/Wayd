import {
  planningIntervalsCreateObjectiveHealthCheck,
  planningIntervalsDeleteObjectiveHealthCheck,
  planningIntervalsGetObjectiveHealthCheck,
  planningIntervalsGetObjectiveHealthChecks,
  planningIntervalsUpdateObjectiveHealthCheck,
} from '@/src/services/api/planning-intervals'
import { apiSlice } from '../apiSlice'
import {
  CreatePlanningIntervalObjectiveHealthCheckRequest,
  PlanningIntervalObjectiveHealthCheckDetailsDto,
  UpdatePlanningIntervalObjectiveHealthCheckRequest,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export interface PiObjectiveHealthCheckScope {
  planningIntervalId: string
  objectiveId: string
}

export interface PiObjectiveHealthCheckRef extends PiObjectiveHealthCheckScope {
  healthCheckId: string
}

export interface CreatePiObjectiveHealthCheckArgs extends PiObjectiveHealthCheckScope {
  request: CreatePlanningIntervalObjectiveHealthCheckRequest
}

export interface UpdatePiObjectiveHealthCheckArgs extends PiObjectiveHealthCheckScope {
  request: UpdatePlanningIntervalObjectiveHealthCheckRequest
}

export const piObjectiveHealthChecksApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getObjectiveHealthChecks: builder.query<
      PlanningIntervalObjectiveHealthCheckDetailsDto[],
      PiObjectiveHealthCheckScope
    >({
      queryFn: ({ planningIntervalId, objectiveId }) =>
        fromApi(() =>
          planningIntervalsGetObjectiveHealthChecks(
            planningIntervalId,
            objectiveId,
          ),
        ),
      providesTags: (result = [], _error, { objectiveId }) => [
        { type: QueryTags.HealthChecksHealthReport, id: objectiveId },
        ...result.map(({ id }) => ({
          type: QueryTags.HealthCheck,
          id,
        })),
      ],
    }),

    getObjectiveHealthCheck: builder.query<
      PlanningIntervalObjectiveHealthCheckDetailsDto,
      PiObjectiveHealthCheckRef
    >({
      queryFn: ({ planningIntervalId, objectiveId, healthCheckId }) =>
        fromApi(() =>
          planningIntervalsGetObjectiveHealthCheck(
            planningIntervalId,
            objectiveId,
            healthCheckId,
          ),
        ),
      providesTags: (_result, _error, { healthCheckId }) => [
        { type: QueryTags.HealthCheck, id: healthCheckId },
      ],
    }),

    createObjectiveHealthCheck: builder.mutation<
      string,
      CreatePiObjectiveHealthCheckArgs
    >({
      queryFn: ({ planningIntervalId, objectiveId, request }) =>
        fromApi(() =>
          planningIntervalsCreateObjectiveHealthCheck(
            planningIntervalId,
            objectiveId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((_result, { objectiveId }) => [
        { type: QueryTags.HealthChecksHealthReport, id: objectiveId },
        { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
        { type: QueryTags.PlanningIntervalObjective, id: objectiveId },
        { type: QueryTags.ActivityLog, id: objectiveId },
      ]),
    }),

    updateObjectiveHealthCheck: builder.mutation<
      PlanningIntervalObjectiveHealthCheckDetailsDto,
      UpdatePiObjectiveHealthCheckArgs
    >({
      queryFn: ({ planningIntervalId, objectiveId, request }) =>
        fromApi(() =>
          planningIntervalsUpdateObjectiveHealthCheck(
            planningIntervalId,
            objectiveId,
            request.id,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((_result, { objectiveId, request }) => [
        { type: QueryTags.HealthCheck, id: request.id },
        { type: QueryTags.HealthChecksHealthReport, id: objectiveId },
        { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
        { type: QueryTags.PlanningIntervalObjective, id: objectiveId },
        { type: QueryTags.ActivityLog, id: objectiveId },
      ]),
    }),

    deleteObjectiveHealthCheck: builder.mutation<
      void,
      PiObjectiveHealthCheckRef
    >({
      queryFn: ({ planningIntervalId, objectiveId, healthCheckId }) =>
        fromApi(() =>
          planningIntervalsDeleteObjectiveHealthCheck(
            planningIntervalId,
            objectiveId,
            healthCheckId,
          ),
        ),
      invalidatesTags: unlessRefused(
        (_result, { objectiveId, healthCheckId }) => [
          { type: QueryTags.HealthCheck, id: healthCheckId },
          { type: QueryTags.HealthChecksHealthReport, id: objectiveId },
          { type: QueryTags.PlanningIntervalObjective, id: 'LIST' },
          { type: QueryTags.PlanningIntervalObjective, id: objectiveId },
          { type: QueryTags.ActivityLog, id: objectiveId },
        ],
      ),
    }),
  }),
})

export const {
  useGetObjectiveHealthChecksQuery,
  useGetObjectiveHealthCheckQuery,
  useCreateObjectiveHealthCheckMutation,
  useUpdateObjectiveHealthCheckMutation,
  useDeleteObjectiveHealthCheckMutation,
} = piObjectiveHealthChecksApi
