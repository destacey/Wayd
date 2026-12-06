import {
  incidentSeveritySetsCreate,
  incidentSeveritySetsDelete,
  incidentSeveritySetsGetSets,
  incidentSeveritySetsSelectSet,
  incidentSeveritySetsSetActiveStatus,
  incidentSeveritySetsUpdate,
} from '@/src/services/api/incident-severity-sets'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  CreateIncidentSeveritySetRequest,
  IncidentSeveritySetDto,
  SelectIncidentSeveritySetRequest,
  SetIncidentSeveritySetActiveStatusRequest,
  UpdateIncidentSeveritySetRequest,
} from '@/src/services/api/wayd.schemas'

export const incidentSeveritySetsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getIncidentSeveritySets: builder.query<
      IncidentSeveritySetDto[],
      boolean | void
    >({
      queryFn: (includeInactive) =>
        fromApi(() =>
          incidentSeveritySetsGetSets({
            includeInactive: includeInactive || undefined,
          }),
        ),
      providesTags: () => [
        { type: QueryTags.IncidentSeveritySet, id: 'LIST' },
      ],
    }),

    createIncidentSeveritySet: builder.mutation<
      string,
      CreateIncidentSeveritySetRequest
    >({
      queryFn: (request) => fromApi(() => incidentSeveritySetsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.IncidentSeveritySet, id: 'LIST' },
      ]),
    }),

    updateIncidentSeveritySet: builder.mutation<
      void,
      UpdateIncidentSeveritySetRequest
    >({
      queryFn: (request) =>
        fromApi(() => incidentSeveritySetsUpdate(request.id, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.IncidentSeveritySet, id: 'LIST' },
      ]),
    }),

    setIncidentSeveritySetActiveStatus: builder.mutation<
      void,
      SetIncidentSeveritySetActiveStatusRequest
    >({
      queryFn: (request) =>
        fromApi(() => incidentSeveritySetsSetActiveStatus(request.id, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.IncidentSeveritySet, id: 'LIST' },
      ]),
    }),

    selectIncidentSeveritySet: builder.mutation<
      void,
      SelectIncidentSeveritySetRequest
    >({
      queryFn: (request) =>
        fromApi(() => incidentSeveritySetsSelectSet(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.IncidentSeveritySet, id: 'LIST' },
      ]),
    }),

    deleteIncidentSeveritySet: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => incidentSeveritySetsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.IncidentSeveritySet, id: 'LIST' },
      ]),
    }),
  }),
})

export const {
  useGetIncidentSeveritySetsQuery,
  useCreateIncidentSeveritySetMutation,
  useUpdateIncidentSeveritySetMutation,
  useSetIncidentSeveritySetActiveStatusMutation,
  useSelectIncidentSeveritySetMutation,
  useDeleteIncidentSeveritySetMutation,
} = incidentSeveritySetsApi
