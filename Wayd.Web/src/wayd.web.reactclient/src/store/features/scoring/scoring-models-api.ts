import {
  scoringModelsActivate,
  scoringModelsAddCriterion,
  scoringModelsAddOutput,
  scoringModelsAddScale,
  scoringModelsAddScaleLevel,
  scoringModelsArchive,
  scoringModelsCreate,
  scoringModelsDelete,
  scoringModelsEvaluate,
  scoringModelsGetActivities,
  scoringModelsGetScoringModel,
  scoringModelsGetScoringModels,
  scoringModelsRemoveCriterion,
  scoringModelsRemoveOutput,
  scoringModelsRemoveScale,
  scoringModelsRemoveScaleLevel,
  scoringModelsReorderCriteria,
  scoringModelsReorderOutputs,
  scoringModelsReorderScaleLevels,
  scoringModelsReorderScales,
  scoringModelsUpdate,
  scoringModelsUpdateCriterion,
  scoringModelsUpdateOutput,
  scoringModelsUpdateScale,
  scoringModelsUpdateScaleLevel,
} from '@/src/services/api/scoring-models'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  CreateScoringModelRequest,
  EvaluateScoringModelRequest,
  PagedResponseOfActivityLogDto,
  ScoringModelCriterionRequest,
  ScoringModelDetailsDto,
  ScoringModelEvaluationDto,
  ScoringModelListDto,
  ScoringModelOutputRequest,
  ScoringModelState,
  ScoringScaleLevelRequest,
  ScoringScaleRequest,
  UpdateScoringModelRequest,
} from '@/src/services/api/wayd.schemas'

export const scoringModelsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getScoringModels: builder.query<
      ScoringModelListDto[],
      ScoringModelState | null | undefined
    >({
      queryFn: (state) =>
        fromApi(() =>
          scoringModelsGetScoringModels({
            state: state ?? undefined,
          }),
        ),
      providesTags: () => [{ type: QueryTags.ScoringModel, id: 'LIST' }],
    }),
    getScoringModel: builder.query<ScoringModelDetailsDto, string>({
      queryFn: (idOrKey) =>
        fromApi(() => scoringModelsGetScoringModel(idOrKey)),
      providesTags: (result, error, arg) => [
        // Tag by the model's GUID id (what mutations invalidate by), plus the original arg so a
        // caller fetching by either id or key still matches. The detail page fetches by key, while
        // update/activate/archive invalidate by id — without the id tag those would never refetch.
        ...(result ? [{ type: QueryTags.ScoringModel, id: result.id }] : []),
        { type: QueryTags.ScoringModel, id: arg },
      ],
    }),
    createScoringModel: builder.mutation<string, CreateScoringModelRequest>({
      queryFn: (request) => fromApi(() => scoringModelsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ScoringModel, id: 'LIST' },
      ]),
    }),
    updateScoringModel: builder.mutation<
      void,
      { id: string } & UpdateScoringModelRequest
    >({
      queryFn: (request) =>
        fromApi(() => scoringModelsUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel, id: 'LIST' },
        { type: QueryTags.ScoringModel, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
    }),
    deleteScoringModel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => scoringModelsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ScoringModel, id: 'LIST' },
      ]),
    }),
    activateScoringModel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => scoringModelsActivate(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel, id: 'LIST' },
        { type: QueryTags.ScoringModel, id: arg },
        { type: QueryTags.ActivityLog, id: arg },
      ]),
    }),
    archiveScoringModel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => scoringModelsArchive(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel, id: 'LIST' },
        { type: QueryTags.ScoringModel, id: arg },
        { type: QueryTags.ActivityLog, id: arg },
      ]),
    }),
    addScoringModelCriterion: builder.mutation<
      string,
      { scoringModelId: string } & ScoringModelCriterionRequest
    >({
      queryFn: ({ scoringModelId, ...request }) =>
        fromApi(() => scoringModelsAddCriterion(scoringModelId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    updateScoringModelCriterion: builder.mutation<
      void,
      {
        scoringModelId: string
        criterionId: string
      } & ScoringModelCriterionRequest
    >({
      queryFn: ({ scoringModelId, criterionId, ...request }) =>
        fromApi(() =>
          scoringModelsUpdateCriterion(scoringModelId, criterionId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    removeScoringModelCriterion: builder.mutation<
      void,
      { scoringModelId: string; criterionId: string }
    >({
      queryFn: ({ scoringModelId, criterionId }) =>
        fromApi(() =>
          scoringModelsRemoveCriterion(scoringModelId, criterionId),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    reorderScoringModelCriteria: builder.mutation<
      void,
      { scoringModelId: string; orderedCriterionIds: string[] }
    >({
      queryFn: ({ scoringModelId, orderedCriterionIds }) =>
        fromApi(() =>
          scoringModelsReorderCriteria(scoringModelId, {
            orderedCriterionIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    addScoringScale: builder.mutation<
      string,
      { scoringModelId: string } & ScoringScaleRequest
    >({
      queryFn: ({ scoringModelId, ...request }) =>
        fromApi(() => scoringModelsAddScale(scoringModelId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    updateScoringScale: builder.mutation<
      void,
      { scoringModelId: string; scaleId: string } & ScoringScaleRequest
    >({
      queryFn: ({ scoringModelId, scaleId, ...request }) =>
        fromApi(() =>
          scoringModelsUpdateScale(scoringModelId, scaleId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    removeScoringScale: builder.mutation<
      void,
      { scoringModelId: string; scaleId: string }
    >({
      queryFn: ({ scoringModelId, scaleId }) =>
        fromApi(() => scoringModelsRemoveScale(scoringModelId, scaleId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    reorderScoringScales: builder.mutation<
      void,
      { scoringModelId: string; orderedScaleIds: string[] }
    >({
      queryFn: ({ scoringModelId, orderedScaleIds }) =>
        fromApi(() =>
          scoringModelsReorderScales(scoringModelId, {
            orderedScaleIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    addScoringScaleLevel: builder.mutation<
      string,
      { scoringModelId: string; scaleId: string } & ScoringScaleLevelRequest
    >({
      queryFn: ({ scoringModelId, scaleId, ...request }) =>
        fromApi(() =>
          scoringModelsAddScaleLevel(scoringModelId, scaleId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    updateScoringScaleLevel: builder.mutation<
      void,
      {
        scoringModelId: string
        scaleId: string
        levelId: string
      } & ScoringScaleLevelRequest
    >({
      queryFn: ({ scoringModelId, scaleId, levelId, ...request }) =>
        fromApi(() =>
          scoringModelsUpdateScaleLevel(
            scoringModelId,
            scaleId,
            levelId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    removeScoringScaleLevel: builder.mutation<
      void,
      { scoringModelId: string; scaleId: string; levelId: string }
    >({
      queryFn: ({ scoringModelId, scaleId, levelId }) =>
        fromApi(() =>
          scoringModelsRemoveScaleLevel(scoringModelId, scaleId, levelId),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    reorderScoringScaleLevels: builder.mutation<
      void,
      { scoringModelId: string; scaleId: string; orderedLevelIds: string[] }
    >({
      queryFn: ({ scoringModelId, scaleId, orderedLevelIds }) =>
        fromApi(() =>
          scoringModelsReorderScaleLevels(scoringModelId, scaleId, {
            orderedLevelIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    addScoringModelOutput: builder.mutation<
      string,
      { scoringModelId: string } & ScoringModelOutputRequest
    >({
      queryFn: ({ scoringModelId, ...request }) =>
        fromApi(() => scoringModelsAddOutput(scoringModelId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    updateScoringModelOutput: builder.mutation<
      void,
      { scoringModelId: string; outputId: string } & ScoringModelOutputRequest
    >({
      queryFn: ({ scoringModelId, outputId, ...request }) =>
        fromApi(() =>
          scoringModelsUpdateOutput(scoringModelId, outputId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    removeScoringModelOutput: builder.mutation<
      void,
      { scoringModelId: string; outputId: string }
    >({
      queryFn: ({ scoringModelId, outputId }) =>
        fromApi(() => scoringModelsRemoveOutput(scoringModelId, outputId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    reorderScoringModelOutputs: builder.mutation<
      void,
      { scoringModelId: string; orderedOutputIds: string[] }
    >({
      queryFn: ({ scoringModelId, orderedOutputIds }) =>
        fromApi(() =>
          scoringModelsReorderOutputs(scoringModelId, {
            orderedOutputIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.scoringModelId },
      ]),
    }),
    getScoringModelActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          scoringModelsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
    evaluateScoringModel: builder.mutation<
      ScoringModelEvaluationDto,
      { scoringModelId: string } & EvaluateScoringModelRequest
    >({
      queryFn: ({ scoringModelId, ...request }) =>
        fromApi(() => scoringModelsEvaluate(scoringModelId, request)),
    }),
  }),
})

export const {
  useGetScoringModelsQuery,
  useGetScoringModelQuery,
  useGetScoringModelActivitiesQuery,
  useLazyGetScoringModelActivitiesQuery,
  useCreateScoringModelMutation,
  useUpdateScoringModelMutation,
  useDeleteScoringModelMutation,
  useActivateScoringModelMutation,
  useArchiveScoringModelMutation,
  useAddScoringModelCriterionMutation,
  useUpdateScoringModelCriterionMutation,
  useRemoveScoringModelCriterionMutation,
  useReorderScoringModelCriteriaMutation,
  useAddScoringScaleMutation,
  useUpdateScoringScaleMutation,
  useRemoveScoringScaleMutation,
  useReorderScoringScalesMutation,
  useAddScoringScaleLevelMutation,
  useUpdateScoringScaleLevelMutation,
  useRemoveScoringScaleLevelMutation,
  useReorderScoringScaleLevelsMutation,
  useAddScoringModelOutputMutation,
  useUpdateScoringModelOutputMutation,
  useRemoveScoringModelOutputMutation,
  useReorderScoringModelOutputsMutation,
  useEvaluateScoringModelMutation,
} = scoringModelsApi
