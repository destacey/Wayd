import {
  projectScoresGetScore,
  projectScoresGetScores,
  projectScoresGetScoringContext,
  projectScoresRecordScore,
} from '@/src/services/api/project-scores'
import { apiSlice } from '../apiSlice'
import {
  ProjectScoreDetailsDto,
  ProjectScoreSummaryDto,
  ProjectScoringContextDto,
  RecordProjectScoreRequest,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { projectActivityTags } from './ppm-activity-tags'

export interface ProjectScoreScope {
  projectId: string
}

export interface ProjectScoreRef extends ProjectScoreScope {
  scoreId: string
}

export interface RecordProjectScoreArgs extends ProjectScoreScope {
  request: RecordProjectScoreRequest
}

export const projectScoresApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProjectScoringContext: builder.query<
      ProjectScoringContextDto,
      ProjectScoreScope
    >({
      queryFn: ({ projectId }) =>
        fromApi(() => projectScoresGetScoringContext(projectId)),
      providesTags: (_result, _error, { projectId }) => [
        { type: QueryTags.ProjectScoringContext, id: projectId },
      ],
    }),

    getProjectScores: builder.query<
      ProjectScoreSummaryDto[],
      ProjectScoreScope
    >({
      queryFn: ({ projectId }) =>
        fromApi(() => projectScoresGetScores(projectId)),
      providesTags: (result = [], _error, { projectId }) => [
        { type: QueryTags.ProjectScore, id: `LIST-${projectId}` },
        ...result.map(({ id }) => ({ type: QueryTags.ProjectScore, id })),
      ],
    }),

    getProjectScore: builder.query<ProjectScoreDetailsDto, ProjectScoreRef>({
      queryFn: ({ projectId, scoreId }) =>
        fromApi(() => projectScoresGetScore(projectId, scoreId)),
      providesTags: (_result, _error, { scoreId }) => [
        { type: QueryTags.ProjectScore, id: scoreId },
      ],
    }),

    recordProjectScore: builder.mutation<string, RecordProjectScoreArgs>({
      queryFn: ({ projectId, request }) =>
        fromApi(() => projectScoresRecordScore(projectId, request)),
      invalidatesTags: unlessRefused((_result, { projectId }) => [
        { type: QueryTags.ProjectScore, id: `LIST-${projectId}` },
        { type: QueryTags.ProjectScoringContext, id: projectId },
        // The project's denormalized currentScore appears on the detail DTO and every ProjectListDto
        // view, so refresh the detail (by id) and the project lists it can appear in.
        { type: QueryTags.Project, id: projectId },
        ...projectActivityTags(projectId),
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.PortfolioRankingScoreboard, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
      ]),
    }),
  }),
})

export const {
  useGetProjectScoringContextQuery,
  useGetProjectScoresQuery,
  useGetProjectScoreQuery,
  useRecordProjectScoreMutation,
} = projectScoresApi
