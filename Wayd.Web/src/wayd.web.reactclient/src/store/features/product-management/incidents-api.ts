import {
  incidentsAddIncidentTimelineNote,
  incidentsApplyIncidentWorkflowAction,
  incidentsCreate,
  incidentsCreateTeamsChat,
  incidentsGetActivities,
  incidentsGetIncident,
  incidentsGetFilterOptions,
  incidentsGetIncidentFigures,
  incidentsGetIncidentTimelineLinkEntries,
  incidentsGetIncidentTimelineNotes,
  incidentsGetIncidentWorkItems,
  incidentsGetIncidentWorkflowActions,
  incidentsGetStatusWorkflow,
  incidentsLinkTeamsChat,
  incidentsManageIncidentWorkItems,
  incidentsUpdateDetails,
} from '@/src/services/api/incidents'
import type { FilterOptionsSource } from '@/src/components/common/wayd-grid'
import { useAppDispatch } from '@/src/hooks'
import { apiSlice } from '../apiSlice'
import {
  DiscussionChannelTypes,
  discussionTag,
} from '../common/discussion-tags'
import { filterOptionsLoader } from '../common/filter-options-source'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import type {
  CreateIncidentRequest,
  IncidentDto,
  ManageIncidentWorkItemsRequest,
  IncidentFiguresDto,
  ListFilterOptionsDto,
  ObjectIdAndKey,
  PagedResponseOfActivityLogDto,
  CreateIncidentTeamsChatRequest,
  LinkIncidentTeamsChatRequest,
  UpdateIncidentDetailsRequest,
  WorkItemsSummaryDto,
  AddIncidentTimelineNoteRequest,
  IncidentTimelineNoteDto,
  IncidentTimelineLinkEntryDto,
  IncidentWorkflowActionDto,
  ApplyIncidentWorkflowActionRequest,
  ProductStatusAlias,
  StatusWorkflowDetailsDto,
} from '@/src/services/api/wayd.schemas'

/** The incidents filter bar's filters, which the figures and the grid share. */
export interface IncidentListFilters {
  statuses?: ProductStatusAlias[]
  severityLevelIds?: string[]
}

/** The incidents grid columns whose values `GET incidents/filter-options` lists. */
export type IncidentFilterField =
  'severity' | 'state' | 'products' | 'releases' | 'reportedBy' | 'commander'

export interface GetIncidentFilterOptionsRequest {
  field: IncidentFilterField
  search: string
}

// Products and releases show the incidents active against them, and an incident's
// targets, severity or status can change which those are.
const activeIncidentHolderTags = [QueryTags.Product, QueryTags.Release]

/**
 * What every change to an incident adds to: its Activity, and its conversation, which shows those changes
 * between the messages. The detail page reads both by the incident's id.
 */
const incidentActivityTags = (id: string) => [
  { type: QueryTags.ActivityLog, id },
  discussionTag({ channelType: DiscussionChannelTypes.Incident, ownerId: id }),
]

export const incidentsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getIncidentFilterOptions: builder.query<
      ListFilterOptionsDto,
      GetIncidentFilterOptionsRequest
    >({
      queryFn: ({ field, search }, { signal }) =>
        fromApi(() =>
          incidentsGetFilterOptions(
            { field, search: search || undefined },
            { signal },
          ),
        ),
      // A new or changed incident may bring a value the cached answer lacks.
      providesTags: [{ type: QueryTags.Incident, id: 'LIST' }],
    }),
    getIncidentFigures: builder.query<
      IncidentFiguresDto,
      IncidentListFilters | undefined
    >({
      queryFn: (args) =>
        fromApi(() =>
          incidentsGetIncidentFigures({
            status: args?.statuses,
            severityLevelId: args?.severityLevelIds,
          }),
        ),
      // Same tag as the list, so creating or changing an incident refreshes the
      // figures. The args omit the page, so paging the grid does not.
      providesTags: [{ type: QueryTags.Incident, id: 'LIST' }],
    }),
    getIncident: builder.query<IncidentDto, string>({
      queryFn: (idOrKey) => fromApi(() => incidentsGetIncident(idOrKey)),
      // Tag by both the resolved id and the route key. Mutations invalidate the
      // id, and a key-only tag never refetches the page that loaded by key.
      providesTags: (result, _error, idOrKey) => [
        ...(result ? [{ type: QueryTags.Incident, id: result.id }] : []),
        { type: QueryTags.Incident, id: idOrKey },
      ],
    }),
    createIncident: builder.mutation<ObjectIdAndKey, CreateIncidentRequest>({
      queryFn: (request) => fromApi(() => incidentsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Incident, id: 'LIST' },
        ...activeIncidentHolderTags,
      ]),
    }),
    createIncidentTeamsChat: builder.mutation<
      void,
      CreateIncidentTeamsChatRequest
    >({
      queryFn: (request) =>
        fromApi(() => incidentsCreateTeamsChat(request.id, request)),
      invalidatesTags: unlessRefused((_result, request) => [
        { type: QueryTags.Incident, id: request.id },
        ...incidentActivityTags(request.id),
      ]),
    }),
    linkIncidentTeamsChat: builder.mutation<void, LinkIncidentTeamsChatRequest>(
      {
        queryFn: (request) =>
          fromApi(() => incidentsLinkTeamsChat(request.id, request)),
        invalidatesTags: unlessRefused((_result, request) => [
          { type: QueryTags.Incident, id: request.id },
          ...incidentActivityTags(request.id),
        ]),
      },
    ),
    updateIncidentDetails: builder.mutation<void, UpdateIncidentDetailsRequest>(
      {
        queryFn: (request) =>
          fromApi(() => incidentsUpdateDetails(request.id, request)),
        invalidatesTags: unlessRefused((_result, request) => [
          { type: QueryTags.Incident, id: request.id },
          { type: QueryTags.Incident, id: 'LIST' },
          ...activeIncidentHolderTags,
          ...incidentActivityTags(request.id),
        ]),
      },
    ),
    getIncidentWorkItems: builder.query<
      WorkItemsSummaryDto,
      { idOrKey: string; incidentId: string }
    >({
      queryFn: ({ idOrKey }) =>
        fromApi(() => incidentsGetIncidentWorkItems(idOrKey)),
      providesTags: (_result, _error, { incidentId }) => [
        { type: QueryTags.IncidentWorkItemsSummary, id: incidentId },
      ],
    }),
    manageIncidentWorkItems: builder.mutation<
      void,
      ManageIncidentWorkItemsRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          incidentsManageIncidentWorkItems(request.incidentId, request),
        ),
      invalidatesTags: unlessRefused((_result, request) => [
        { type: QueryTags.IncidentWorkItemsSummary, id: request.incidentId },
        {
          type: QueryTags.IncidentTimelineLinkEntries,
          id: request.incidentId,
        },
        ...incidentActivityTags(request.incidentId),
      ]),
    }),
    getIncidentTimelineNotes: builder.query<
      IncidentTimelineNoteDto[],
      { idOrKey: string; incidentId: string }
    >({
      queryFn: ({ idOrKey }) =>
        fromApi(() => incidentsGetIncidentTimelineNotes(idOrKey)),
      providesTags: (_result, _error, { incidentId }) => [
        { type: QueryTags.IncidentTimelineNotes, id: incidentId },
      ],
    }),
    getIncidentTimelineLinkEntries: builder.query<
      IncidentTimelineLinkEntryDto[],
      { idOrKey: string; incidentId: string }
    >({
      queryFn: ({ idOrKey }) =>
        fromApi(() => incidentsGetIncidentTimelineLinkEntries(idOrKey)),
      providesTags: (_result, _error, { incidentId }) => [
        { type: QueryTags.IncidentTimelineLinkEntries, id: incidentId },
      ],
    }),
    addIncidentTimelineNote: builder.mutation<
      string,
      AddIncidentTimelineNoteRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          incidentsAddIncidentTimelineNote(request.incidentId, request),
        ),
      invalidatesTags: unlessRefused((_result, request) => [
        { type: QueryTags.IncidentTimelineNotes, id: request.incidentId },
        { type: QueryTags.Incident, id: request.incidentId },
        ...incidentActivityTags(request.incidentId),
      ]),
    }),
    getIncidentStatusWorkflow: builder.query<StatusWorkflowDetailsDto, string>({
      queryFn: (incidentId) =>
        fromApi(() => incidentsGetStatusWorkflow(incidentId)),
      providesTags: (result, _error, incidentId) => [
        ...(result
          ? [{ type: QueryTags.StatusWorkflow as const, id: result.id }]
          : []),
        { type: QueryTags.Incident, id: incidentId },
      ],
    }),
    getIncidentWorkflowActions: builder.query<
      IncidentWorkflowActionDto[],
      string
    >({
      queryFn: (idOrKey) =>
        fromApi(() => incidentsGetIncidentWorkflowActions(idOrKey)),
      providesTags: (_result, _error, idOrKey) => [
        { type: QueryTags.WorkflowActions, id: idOrKey },
      ],
    }),
    applyIncidentWorkflowAction: builder.mutation<
      void,
      {
        id: string
        idOrKey: string
        request: ApplyIncidentWorkflowActionRequest
      }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => incidentsApplyIncidentWorkflowAction(id, request)),
      invalidatesTags: unlessRefused((_result, { id, idOrKey }) => [
        { type: QueryTags.Incident, id },
        { type: QueryTags.Incident, id: idOrKey },
        { type: QueryTags.Incident, id: 'LIST' },
        { type: QueryTags.WorkflowActions, id: idOrKey },
        ...activeIncidentHolderTags,
        ...incidentActivityTags(id),
      ]),
    }),
    getIncidentActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          incidentsGetActivities(String(idOrKey), { page, pageSize }),
        ),
      providesTags: (_result, _error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetIncidentFiguresQuery,
  useGetIncidentQuery,
  useCreateIncidentMutation,
  useCreateIncidentTeamsChatMutation,
  useLinkIncidentTeamsChatMutation,
  useUpdateIncidentDetailsMutation,
  useGetIncidentWorkItemsQuery,
  useManageIncidentWorkItemsMutation,
  useGetIncidentTimelineNotesQuery,
  useGetIncidentTimelineLinkEntriesQuery,
  useAddIncidentTimelineNoteMutation,
  useGetIncidentStatusWorkflowQuery,
  useGetIncidentWorkflowActionsQuery,
  useApplyIncidentWorkflowActionMutation,
  useGetIncidentActivitiesQuery,
  useLazyGetIncidentActivitiesQuery,
} = incidentsApi

/**
 * The set filter source for one incidents grid column, read through
 * `getIncidentFilterOptions` so each search is cached.
 */
export const useIncidentFilterOptions = () => {
  const dispatch = useAppDispatch()
  return (
    field: IncidentFilterField,
    extra: Omit<FilterOptionsSource, 'load'> = {},
  ): FilterOptionsSource => ({
    load: filterOptionsLoader(
      dispatch,
      incidentsApi.endpoints.getIncidentFilterOptions,
      (search) => ({ field, search }),
    ),
    ...extra,
  })
}
