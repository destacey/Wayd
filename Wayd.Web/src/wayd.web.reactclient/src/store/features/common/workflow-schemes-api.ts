import {
  ChangeWorkflowSchemeDefaultRequest,
  CloneWorkflowSchemeRequest,
  CreateRecordTypeRequest,
  CreateWorkflowSchemeRequest,
  RecordTypeDto,
  RenameRecordTypeRequest,
  SetWorkflowSchemeEntryRequest,
  UpdateWorkflowSchemeRequest,
  WorkflowSchemeChangePreviewDto,
  WorkflowSchemeDetailsDto,
  WorkflowSchemeListDto,
} from '@/src/services/api/wayd.schemas'
import {
  recordTypesActivate,
  recordTypesCreate,
  recordTypesDeactivate,
  recordTypesGetRecordTypes,
  recordTypesRename,
} from '@/src/services/api/record-types'
import {
  workflowSchemesChangeDefault,
  workflowSchemesClone,
  workflowSchemesCreate,
  workflowSchemesDelete,
  workflowSchemesGetWorkflowScheme,
  workflowSchemesGetWorkflowSchemes,
  workflowSchemesPreviewDefault,
  workflowSchemesPreviewEntry,
  workflowSchemesSetEntry,
  workflowSchemesUpdate,
} from '@/src/services/api/workflow-schemes'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

const schemeTags = (id: string) => [
  { type: QueryTags.WorkflowScheme, id: 'LIST' },
  { type: QueryTags.WorkflowScheme, id },
]

/**
 * A change that moves records rewrites their statuses and histories, and
 * changes which workflows are in use, which every workflow's details report.
 */
const recordMoveTags = (id: string) => [
  ...schemeTags(id),
  { type: QueryTags.WorkflowAssignment, id: 'LIST' },
  { type: QueryTags.StatusWorkflow },
  { type: QueryTags.StatusHistory },
]

export const workflowSchemesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getRecordTypes: builder.query<RecordTypeDto[], string | undefined>({
      queryFn: (ownerType) =>
        fromApi(() => recordTypesGetRecordTypes({ ownerType: ownerType })),
      providesTags: () => [{ type: QueryTags.RecordType, id: 'LIST' }],
    }),

    createRecordType: builder.mutation<string, CreateRecordTypeRequest>({
      queryFn: (request) => fromApi(() => recordTypesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.RecordType, id: 'LIST' },
      ]),
    }),

    renameRecordType: builder.mutation<
      void,
      { id: string; request: RenameRecordTypeRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => recordTypesRename(id, request)),
      // A scheme's entries are listed by record type name.
      invalidatesTags: unlessRefused([
        { type: QueryTags.RecordType, id: 'LIST' },
        { type: QueryTags.WorkflowScheme },
      ]),
    }),

    setRecordTypeActive: builder.mutation<
      void,
      { id: string; isActive: boolean }
    >({
      queryFn: ({ id, isActive }) =>
        fromApi(() =>
          isActive ? recordTypesActivate(id) : recordTypesDeactivate(id),
        ),
      invalidatesTags: unlessRefused([
        { type: QueryTags.RecordType, id: 'LIST' },
      ]),
    }),

    getWorkflowSchemes: builder.query<
      WorkflowSchemeListDto[],
      string | undefined
    >({
      queryFn: (ownerType) =>
        fromApi(() =>
          workflowSchemesGetWorkflowSchemes({
            ownerType: ownerType,
          }),
        ),
      providesTags: () => [{ type: QueryTags.WorkflowScheme, id: 'LIST' }],
    }),

    getWorkflowScheme: builder.query<WorkflowSchemeDetailsDto, string>({
      queryFn: (idOrKey) =>
        fromApi(() => workflowSchemesGetWorkflowScheme(idOrKey)),
      // Fetched by key, invalidated by id, so tagged with both.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.WorkflowScheme, id: result.id }] : []),
        { type: QueryTags.WorkflowScheme, id: arg },
      ],
    }),

    createWorkflowScheme: builder.mutation<string, CreateWorkflowSchemeRequest>(
      {
        queryFn: (request) => fromApi(() => workflowSchemesCreate(request)),
        invalidatesTags: unlessRefused([
          { type: QueryTags.WorkflowScheme, id: 'LIST' },
        ]),
      },
    ),

    updateWorkflowScheme: builder.mutation<
      void,
      { id: string; request: UpdateWorkflowSchemeRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => workflowSchemesUpdate(id, request)),
      invalidatesTags: unlessRefused((result, arg) => schemeTags(arg.id)),
    }),

    cloneWorkflowScheme: builder.mutation<
      string,
      { id: string; request: CloneWorkflowSchemeRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => workflowSchemesClone(id, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.WorkflowScheme, id: 'LIST' },
      ]),
    }),

    deleteWorkflowScheme: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => workflowSchemesDelete(id)),
      // The list only: invalidating the deleted scheme's own tag would refetch
      // the details page still showing it, which now 404s.
      invalidatesTags: unlessRefused([
        { type: QueryTags.WorkflowScheme, id: 'LIST' },
      ]),
    }),

    previewWorkflowSchemeEntry: builder.query<
      WorkflowSchemeChangePreviewDto,
      { schemeId: string; recordTypeId: string; workflowId?: string }
    >({
      queryFn: ({ schemeId, recordTypeId, workflowId }) =>
        fromApi(() =>
          workflowSchemesPreviewEntry(schemeId, recordTypeId, {
            workflowId: workflowId,
          }),
        ),
      // Counts go stale as records move, so never served from cache.
      keepUnusedDataFor: 0,
    }),

    previewWorkflowSchemeDefault: builder.query<
      WorkflowSchemeChangePreviewDto,
      { schemeId: string; workflowId: string }
    >({
      queryFn: ({ schemeId, workflowId }) =>
        fromApi(() =>
          workflowSchemesPreviewDefault(schemeId, {
            workflowId: workflowId,
          }),
        ),
      keepUnusedDataFor: 0,
    }),

    setWorkflowSchemeEntry: builder.mutation<
      number,
      {
        schemeId: string
        recordTypeId: string
        request: SetWorkflowSchemeEntryRequest
      }
    >({
      queryFn: ({ schemeId, recordTypeId, request }) =>
        fromApi(() => workflowSchemesSetEntry(schemeId, recordTypeId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        recordMoveTags(arg.schemeId),
      ),
    }),

    changeWorkflowSchemeDefault: builder.mutation<
      number,
      { schemeId: string; request: ChangeWorkflowSchemeDefaultRequest }
    >({
      queryFn: ({ schemeId, request }) =>
        fromApi(() => workflowSchemesChangeDefault(schemeId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        recordMoveTags(arg.schemeId),
      ),
    }),
  }),
})

export const {
  useGetRecordTypesQuery,
  useCreateRecordTypeMutation,
  useRenameRecordTypeMutation,
  useSetRecordTypeActiveMutation,
  useGetWorkflowSchemesQuery,
  useGetWorkflowSchemeQuery,
  useCreateWorkflowSchemeMutation,
  useUpdateWorkflowSchemeMutation,
  useCloneWorkflowSchemeMutation,
  useDeleteWorkflowSchemeMutation,
  usePreviewWorkflowSchemeEntryQuery,
  usePreviewWorkflowSchemeDefaultQuery,
  useSetWorkflowSchemeEntryMutation,
  useChangeWorkflowSchemeDefaultMutation,
} = workflowSchemesApi
