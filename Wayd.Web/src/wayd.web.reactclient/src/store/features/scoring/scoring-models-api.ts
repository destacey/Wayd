import {
  scoringModelsArchive,
  scoringModelsCreate,
  scoringModelsCreateVersion,
  scoringModelsDelete,
  scoringModelsGetActivities,
  scoringModelsGetScoringModel,
  scoringModelsGetScoringModels,
  scoringModelsGetVersions,
  scoringModelsUpdate,
} from '@/src/services/api/scoring-models'
import {
  scoringModelVersionsActivate,
  scoringModelVersionsAddCriterion,
  scoringModelVersionsAddOutput,
  scoringModelVersionsAddScale,
  scoringModelVersionsAddScaleLevel,
  scoringModelVersionsDeleteVersion,
  scoringModelVersionsEvaluate,
  scoringModelVersionsGetVersion,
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
  scoringModelVersionsUpdateVersion,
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
  ScoringModelVersionListDto,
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
    getScoringModelVersions: builder.query<
      ScoringModelVersionListDto[],
      string
    >({
      queryFn: (idOrKey) => fromApi(() => scoringModelsGetVersions(idOrKey)),
      // Also VERSIONS: a call that adds or removes a version has the model's id, while this may be read by its key.
      providesTags: (result, error, idOrKey) => [
        { type: QueryTags.ScoringModel, id: `versions-${idOrKey}` },
        { type: QueryTags.ScoringModel, id: 'VERSIONS' },
      ],
    }),
    getScoringModelVersion: builder.query<ScoringModelDetailsDto, string>({
      queryFn: (versionId) =>
        fromApi(() => scoringModelVersionsGetVersion(versionId)),
      // Also family-{model id}, for the model's own edits (name, state) shown on every version. Deleting a draft does
      // not invalidate it, so the deleted version is not refetched while still on screen.
      providesTags: (result, error, versionId) => [
        { type: QueryTags.ScoringModel, id: `version-${versionId}` },
        ...(result
          ? [{ type: QueryTags.ScoringModel, id: `family-${result.id}` }]
          : []),
      ],
    }),
    createScoringModelVersion: builder.mutation<
      string,
      { id: string; changeNote?: string | null }
    >({
      queryFn: ({ id, changeNote }) =>
        fromApi(() => scoringModelsCreateVersion(id, { changeNote })),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    updateScoringModelVersion: builder.mutation<
      void,
      { versionId: string; changeNote?: string | null }
    >({
      queryFn: ({ versionId, changeNote }) =>
        fromApi(() =>
          scoringModelVersionsUpdateVersion(versionId, { changeNote }),
        ),
      invalidatesTags: unlessRefused([{ type: QueryTags.ScoringModel }]),
    }),
    // Deletes a draft; `id` is its model's. Not by type: that would refetch the deleted version, still on screen
    // until the page moves off it, and fail.
    deleteScoringModelVersion: builder.mutation<
      void,
      { id: string; versionId: string }
    >({
      queryFn: ({ versionId }) =>
        fromApi(() => scoringModelVersionsDeleteVersion(versionId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel, id: 'LIST' },
        { type: QueryTags.ScoringModel, id: 'VERSIONS' },
        { type: QueryTags.ScoringModel, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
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
        { type: QueryTags.ScoringModel, id: `family-${arg.id}` },
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
    }),
    deleteScoringModel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => scoringModelsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ScoringModel, id: 'LIST' },
      ]),
    }),
    // Activates the version; `id` is its model's, whose history it reaches. By type for the rest: the version it
    // supersedes, and the model's version list, are tagged by ids the call does not have. Project scores taken with
    // the superseded version now need a re-score, so every view that flags one reloads.
    activateScoringModel: builder.mutation<
      void,
      { id: string; versionId: string }
    >({
      queryFn: ({ versionId }) =>
        fromApi(() => scoringModelVersionsActivate(versionId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel },
        { type: QueryTags.ActivityLog, id: arg.id },
        { type: QueryTags.Project },
        { type: QueryTags.PortfolioProjects },
        { type: QueryTags.ProgramProjects },
        { type: QueryTags.PortfolioRankingScoreboard },
      ]),
    }),
    archiveScoringModel: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => scoringModelsArchive(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ScoringModel, id: 'LIST' },
        { type: QueryTags.ScoringModel, id: arg },
        { type: QueryTags.ScoringModel, id: `family-${arg}` },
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
  useGetScoringModelVersionsQuery,
  useGetScoringModelVersionQuery,
  useCreateScoringModelVersionMutation,
  useUpdateScoringModelVersionMutation,
  useDeleteScoringModelVersionMutation,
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
