import {
  scoringModelsArchive,
  scoringModelsCreate,
  scoringModelsDelete,
  scoringModelsGetActivities,
  scoringModelsGetScoringModel,
  scoringModelsGetScoringModels,
  scoringModelsUpdate,
} from '@/src/services/api/scoring-models'
import {
  scoringModelVersionsActivate,
  scoringModelVersionsAddCriterion,
  scoringModelVersionsAddOutput,
  scoringModelVersionsAddScale,
  scoringModelVersionsAddScaleLevel,
  scoringModelVersionsEvaluate,
  scoringModelVersionsRemoveCriterion,
  scoringModelVersionsRemoveOutput,
  scoringModelVersionsRemoveScale,
  scoringModelVersionsRemoveScaleLevel,
  scoringModelVersionsReorderCriteria,
  scoringModelVersionsReorderOutputs,
  scoringModelVersionsReorderScaleLevels,
  scoringModelVersionsReorderScales,
  scoringModelVersionsUpdateCriterion,
  scoringModelVersionsUpdateOutput,
  scoringModelVersionsUpdateScale,
  scoringModelVersionsUpdateScaleLevel,
} from '@/src/services/api/scoring-model-versions'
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
    // Activates the version; `id` is its model's, which the model's queries are tagged by.
    activateScoringModel: builder.mutation<
      void,
      { id: string; versionId: string }
    >({
      queryFn: ({ versionId }) =>
        fromApi(() => scoringModelVersionsActivate(versionId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel, id: 'LIST' },
        { type: QueryTags.ScoringModel, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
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
      { versionId: string } & ScoringModelCriterionRequest
    >({
      queryFn: ({ versionId, ...request }) =>
        fromApi(() => scoringModelVersionsAddCriterion(versionId, request)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    updateScoringModelCriterion: builder.mutation<
      void,
      {
        versionId: string
        criterionId: string
      } & ScoringModelCriterionRequest
    >({
      queryFn: ({ versionId, criterionId, ...request }) =>
        fromApi(() =>
          scoringModelVersionsUpdateCriterion(versionId, criterionId, request),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    removeScoringModelCriterion: builder.mutation<
      void,
      { versionId: string; criterionId: string }
    >({
      queryFn: ({ versionId, criterionId }) =>
        fromApi(() =>
          scoringModelVersionsRemoveCriterion(versionId, criterionId),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    reorderScoringModelCriteria: builder.mutation<
      void,
      { versionId: string; orderedCriterionIds: string[] }
    >({
      queryFn: ({ versionId, orderedCriterionIds }) =>
        fromApi(() =>
          scoringModelVersionsReorderCriteria(versionId, {
            orderedCriterionIds,
          }),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    addScoringScale: builder.mutation<
      string,
      { versionId: string } & ScoringScaleRequest
    >({
      queryFn: ({ versionId, ...request }) =>
        fromApi(() => scoringModelVersionsAddScale(versionId, request)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    updateScoringScale: builder.mutation<
      void,
      { versionId: string; scaleId: string } & ScoringScaleRequest
    >({
      queryFn: ({ versionId, scaleId, ...request }) =>
        fromApi(() =>
          scoringModelVersionsUpdateScale(versionId, scaleId, request),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    removeScoringScale: builder.mutation<
      void,
      { versionId: string; scaleId: string }
    >({
      queryFn: ({ versionId, scaleId }) =>
        fromApi(() => scoringModelVersionsRemoveScale(versionId, scaleId)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    reorderScoringScales: builder.mutation<
      void,
      { versionId: string; orderedScaleIds: string[] }
    >({
      queryFn: ({ versionId, orderedScaleIds }) =>
        fromApi(() =>
          scoringModelVersionsReorderScales(versionId, {
            orderedScaleIds,
          }),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    addScoringScaleLevel: builder.mutation<
      string,
      { versionId: string; scaleId: string } & ScoringScaleLevelRequest
    >({
      queryFn: ({ versionId, scaleId, ...request }) =>
        fromApi(() =>
          scoringModelVersionsAddScaleLevel(versionId, scaleId, request),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    updateScoringScaleLevel: builder.mutation<
      void,
      {
        versionId: string
        scaleId: string
        levelId: string
      } & ScoringScaleLevelRequest
    >({
      queryFn: ({ versionId, scaleId, levelId, ...request }) =>
        fromApi(() =>
          scoringModelVersionsUpdateScaleLevel(
            versionId,
            scaleId,
            levelId,
            request,
          ),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    removeScoringScaleLevel: builder.mutation<
      void,
      { versionId: string; scaleId: string; levelId: string }
    >({
      queryFn: ({ versionId, scaleId, levelId }) =>
        fromApi(() =>
          scoringModelVersionsRemoveScaleLevel(versionId, scaleId, levelId),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    reorderScoringScaleLevels: builder.mutation<
      void,
      { versionId: string; scaleId: string; orderedLevelIds: string[] }
    >({
      queryFn: ({ versionId, scaleId, orderedLevelIds }) =>
        fromApi(() =>
          scoringModelVersionsReorderScaleLevels(versionId, scaleId, {
            orderedLevelIds,
          }),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    addScoringModelOutput: builder.mutation<
      string,
      { versionId: string } & ScoringModelOutputRequest
    >({
      queryFn: ({ versionId, ...request }) =>
        fromApi(() => scoringModelVersionsAddOutput(versionId, request)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    updateScoringModelOutput: builder.mutation<
      void,
      { versionId: string; outputId: string } & ScoringModelOutputRequest
    >({
      queryFn: ({ versionId, outputId, ...request }) =>
        fromApi(() =>
          scoringModelVersionsUpdateOutput(versionId, outputId, request),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    removeScoringModelOutput: builder.mutation<
      void,
      { versionId: string; outputId: string }
    >({
      queryFn: ({ versionId, outputId }) =>
        fromApi(() => scoringModelVersionsRemoveOutput(versionId, outputId)),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    reorderScoringModelOutputs: builder.mutation<
      void,
      { versionId: string; orderedOutputIds: string[] }
    >({
      queryFn: ({ versionId, orderedOutputIds }) =>
        fromApi(() =>
          scoringModelVersionsReorderOutputs(versionId, {
            orderedOutputIds,
          }),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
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
      // Also a ScoringModel tag: a definition change is made on a version, whose id the call has, while the history
      // is read by the model's, so it reaches this through the type rather than an id.
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
        { type: QueryTags.ScoringModel, id: `activities-${idOrKey}` },
      ],
    }),
    evaluateScoringModel: builder.mutation<
      ScoringModelEvaluationDto,
      { versionId: string } & EvaluateScoringModelRequest
    >({
      queryFn: ({ versionId, ...request }) =>
        fromApi(() => scoringModelVersionsEvaluate(versionId, request)),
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
