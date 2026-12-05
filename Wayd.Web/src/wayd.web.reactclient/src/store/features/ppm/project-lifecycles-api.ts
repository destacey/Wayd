import {
  projectLifecyclesActivate,
  projectLifecyclesAddStage,
  projectLifecyclesArchive,
  projectLifecyclesCreate,
  projectLifecyclesDelete,
  projectLifecyclesGetProjectLifecycle,
  projectLifecyclesGetProjectLifecycles,
  projectLifecyclesRemoveStage,
  projectLifecyclesReorderStages,
  projectLifecyclesUpdate,
  projectLifecyclesUpdateStage,
} from '@/src/services/api/project-lifecycles'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  CreateProjectLifecycleRequest,
  ProjectLifecycleDetailsDto,
  ProjectLifecycleListDto,
  ProjectLifecycleStageRequest,
  ProjectLifecycleState,
  UpdateProjectLifecycleRequest,
} from '@/src/services/api/wayd.schemas'

export const projectLifecyclesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProjectLifecycles: builder.query<
      ProjectLifecycleListDto[],
      ProjectLifecycleState | null | undefined
    >({
      queryFn: (state) =>
        fromApi(() =>
          projectLifecyclesGetProjectLifecycles({
            state: state ?? undefined,
          }),
        ),
      providesTags: () => [{ type: QueryTags.ProjectLifecycle }],
    }),
    getProjectLifecycle: builder.query<ProjectLifecycleDetailsDto, string>({
      queryFn: (idOrKey) =>
        fromApi(() => projectLifecyclesGetProjectLifecycle(idOrKey)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.ProjectLifecycle, id: arg },
      ],
    }),
    createProjectLifecycle: builder.mutation<
      string,
      CreateProjectLifecycleRequest
    >({
      queryFn: (request) => fromApi(() => projectLifecyclesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProjectLifecycle, id: 'LIST' },
      ]),
    }),
    updateProjectLifecycle: builder.mutation<
      void,
      { id: string } & UpdateProjectLifecycleRequest
    >({
      queryFn: (request) =>
        fromApi(() => projectLifecyclesUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ProjectLifecycle, id: 'LIST' },
        { type: QueryTags.ProjectLifecycle, id: arg.id },
      ]),
    }),
    deleteProjectLifecycle: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => projectLifecyclesDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProjectLifecycle, id: 'LIST' },
      ]),
    }),
    activateProjectLifecycle: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => projectLifecyclesActivate(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ProjectLifecycle, id: 'LIST' },
        { type: QueryTags.ProjectLifecycle, id: arg },
      ]),
    }),
    archiveProjectLifecycle: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => projectLifecyclesArchive(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ProjectLifecycle, id: 'LIST' },
        { type: QueryTags.ProjectLifecycle, id: arg },
      ]),
    }),
    addProjectLifecycleStage: builder.mutation<
      string,
      { lifecycleId: string } & ProjectLifecycleStageRequest
    >({
      queryFn: ({ lifecycleId, ...request }) =>
        fromApi(() => projectLifecyclesAddStage(lifecycleId, request)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ProjectLifecycle }]),
    }),
    updateProjectLifecycleStage: builder.mutation<
      void,
      { lifecycleId: string; stageId: string } & ProjectLifecycleStageRequest
    >({
      queryFn: ({ lifecycleId, stageId, ...request }) =>
        fromApi(() =>
          projectLifecyclesUpdateStage(lifecycleId, stageId, request),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ProjectLifecycle }]),
    }),
    removeProjectLifecycleStage: builder.mutation<
      void,
      { lifecycleId: string; stageId: string }
    >({
      queryFn: ({ lifecycleId, stageId }) =>
        fromApi(() => projectLifecyclesRemoveStage(lifecycleId, stageId)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ProjectLifecycle }]),
    }),
    reorderProjectLifecycleStages: builder.mutation<
      void,
      { lifecycleId: string; orderedStageIds: string[] }
    >({
      queryFn: ({ lifecycleId, orderedStageIds }) =>
        fromApi(() =>
          projectLifecyclesReorderStages(lifecycleId, {
            orderedStageIds,
          }),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ProjectLifecycle }]),
    }),
  }),
})

export const {
  useGetProjectLifecyclesQuery,
  useGetProjectLifecycleQuery,
  useCreateProjectLifecycleMutation,
  useUpdateProjectLifecycleMutation,
  useDeleteProjectLifecycleMutation,
  useActivateProjectLifecycleMutation,
  useArchiveProjectLifecycleMutation,
  useAddProjectLifecycleStageMutation,
  useUpdateProjectLifecycleStageMutation,
  useRemoveProjectLifecycleStageMutation,
  useReorderProjectLifecycleStagesMutation,
} = projectLifecyclesApi
