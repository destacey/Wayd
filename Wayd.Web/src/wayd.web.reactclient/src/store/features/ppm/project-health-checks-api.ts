import {
  projectHealthChecksCreateHealthCheck,
  projectHealthChecksDeleteHealthCheck,
  projectHealthChecksGetHealthCheck,
  projectHealthChecksGetHealthChecks,
  projectHealthChecksUpdateHealthCheck,
} from '@/src/services/api/project-health-checks'
import { apiSlice } from '../apiSlice'
import {
  CreateProjectHealthCheckRequest,
  ProjectHealthCheckDetailsDto,
  UpdateProjectHealthCheckRequest,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import { projectActivityTags } from './ppm-activity-tags'

export interface ProjectHealthCheckScope {
  projectId: string
}

export interface ProjectHealthCheckRef extends ProjectHealthCheckScope {
  healthCheckId: string
}

export interface CreateProjectHealthCheckArgs extends ProjectHealthCheckScope {
  request: CreateProjectHealthCheckRequest
}

export interface UpdateProjectHealthCheckArgs extends ProjectHealthCheckScope {
  request: UpdateProjectHealthCheckRequest & { id: string }
}

export const projectHealthChecksApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProjectHealthChecks: builder.query<
      ProjectHealthCheckDetailsDto[],
      ProjectHealthCheckScope
    >({
      queryFn: ({ projectId }) =>
        fromApi(() => projectHealthChecksGetHealthChecks(projectId)),
      providesTags: (result = [], _error, { projectId }) => [
        { type: QueryTags.ProjectHealthChecksHealthReport, id: projectId },
        ...result.map(({ id }) => ({
          type: QueryTags.ProjectHealthCheck,
          id,
        })),
      ],
    }),

    getProjectHealthCheck: builder.query<
      ProjectHealthCheckDetailsDto,
      ProjectHealthCheckRef
    >({
      queryFn: ({ projectId, healthCheckId }) =>
        fromApi(() =>
          projectHealthChecksGetHealthCheck(projectId, healthCheckId),
        ),
      providesTags: (_result, _error, { healthCheckId }) => [
        { type: QueryTags.ProjectHealthCheck, id: healthCheckId },
      ],
    }),

    createProjectHealthCheck: builder.mutation<
      string,
      CreateProjectHealthCheckArgs
    >({
      queryFn: ({ projectId, request }) =>
        fromApi(() => projectHealthChecksCreateHealthCheck(projectId, request)),
      invalidatesTags: unlessRefused((_result, { projectId }) => [
        { type: QueryTags.ProjectHealthChecksHealthReport, id: projectId },
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: projectId },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(projectId),
      ]),
    }),

    updateProjectHealthCheck: builder.mutation<
      ProjectHealthCheckDetailsDto,
      UpdateProjectHealthCheckArgs
    >({
      queryFn: ({ projectId, request }) =>
        fromApi(() =>
          projectHealthChecksUpdateHealthCheck(projectId, request.id, request),
        ),
      invalidatesTags: unlessRefused((_result, { projectId, request }) => [
        { type: QueryTags.ProjectHealthCheck, id: request.id },
        { type: QueryTags.ProjectHealthChecksHealthReport, id: projectId },
        { type: QueryTags.Project, id: 'LIST' },
        { type: QueryTags.Project, id: projectId },
        { type: QueryTags.PortfolioProjects, id: 'LIST' },
        { type: QueryTags.ProgramProjects, id: 'LIST' },
        ...projectActivityTags(projectId),
      ]),
    }),

    deleteProjectHealthCheck: builder.mutation<void, ProjectHealthCheckRef>({
      queryFn: ({ projectId, healthCheckId }) =>
        fromApi(() =>
          projectHealthChecksDeleteHealthCheck(projectId, healthCheckId),
        ),
      invalidatesTags: unlessRefused(
        (_result, { projectId, healthCheckId }) => [
          { type: QueryTags.ProjectHealthCheck, id: healthCheckId },
          { type: QueryTags.ProjectHealthChecksHealthReport, id: projectId },
          { type: QueryTags.Project, id: 'LIST' },
          { type: QueryTags.Project, id: projectId },
          { type: QueryTags.PortfolioProjects, id: 'LIST' },
          { type: QueryTags.ProgramProjects, id: 'LIST' },
          ...projectActivityTags(projectId),
        ],
      ),
    }),
  }),
})

export const {
  useGetProjectHealthChecksQuery,
  useGetProjectHealthCheckQuery,
  useCreateProjectHealthCheckMutation,
  useUpdateProjectHealthCheckMutation,
  useDeleteProjectHealthCheckMutation,
} = projectHealthChecksApi
