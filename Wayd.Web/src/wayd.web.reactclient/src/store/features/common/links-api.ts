import {
  linksCreate,
  linksDelete,
  linksGetLinks,
  linksUpdate,
} from '@/src/services/api/links'
import { LinkRequest, RecordLinksDto } from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import {
  type DiscussionChannelType,
  DiscussionChannelTypes,
  discussionTag,
} from './discussion-tags'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

/**
 * The kinds of record that can carry links, as the API names them. Each is
 * registered on the server with the rules for who may read and change them.
 */
export const LinkOwnerTypes = {
  Team: 'organization.team',
  PlanningInterval: 'planning.planning-interval',
  PlanningIntervalObjective: 'planning.planning-interval-objective',
  Risk: 'planning.risk',
  Portfolio: 'ppm.portfolio',
  Program: 'ppm.program',
  Project: 'ppm.project',
  StrategicInitiative: 'ppm.strategic-initiative',
  Incident: 'product.incident',
  Sprint: 'work.sprint',
} as const

export type LinkOwnerType = (typeof LinkOwnerTypes)[keyof typeof LinkOwnerTypes]

/** The record a set of links belongs to. */
export interface LinkOwner {
  ownerType: LinkOwnerType
  ownerId: string
}

/** One link on a record. */
export interface LinkTarget extends LinkOwner {
  linkId: string
}

const ownerTag = ({ ownerType, ownerId }: LinkOwner) => ({
  type: QueryTags.Links,
  id: `${ownerType}:${ownerId}`,
})

/** The conversation of each kind of record that can carry both links and one. */
const conversationOf: Partial<Record<LinkOwnerType, DiscussionChannelType>> = {
  [LinkOwnerTypes.Project]: DiscussionChannelTypes.Project,
  [LinkOwnerTypes.Incident]: DiscussionChannelTypes.Incident,
}

/**
 * What changing a record's links refreshes: the links, the record's Activity,
 * where every link event is filed, its conversation, which shows its Activity
 * between the messages, and an incident's timeline, which records each change
 * as an entry.
 */
const ownerWriteTags = (owner: LinkOwner) => {
  const channelType = conversationOf[owner.ownerType]

  return [
    ownerTag(owner),
    { type: QueryTags.ActivityLog, id: owner.ownerId },
    ...(channelType
      ? [discussionTag({ channelType, ownerId: owner.ownerId })]
      : []),
    ...(owner.ownerType === LinkOwnerTypes.Incident
      ? [{ type: QueryTags.IncidentTimelineLinkEntries, id: owner.ownerId }]
      : []),
  ]
}

export const linksApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getLinks: builder.query<RecordLinksDto, LinkOwner>({
      queryFn: ({ ownerType, ownerId }) =>
        fromApi(() => linksGetLinks(ownerType, ownerId)),
      providesTags: (result, error, args) => [ownerTag(args)],
    }),

    createLink: builder.mutation<string, LinkOwner & { request: LinkRequest }>({
      queryFn: ({ ownerType, ownerId, request }) =>
        fromApi(() => linksCreate(ownerType, ownerId, request)),
      invalidatesTags: unlessRefused((result, args) => ownerWriteTags(args)),
    }),

    updateLink: builder.mutation<null, LinkTarget & { request: LinkRequest }>({
      queryFn: ({ ownerType, ownerId, linkId, request }) =>
        fromApi(() => linksUpdate(ownerType, ownerId, linkId, request)),
      invalidatesTags: unlessRefused((result, args) => ownerWriteTags(args)),
    }),

    deleteLink: builder.mutation<null, LinkTarget>({
      queryFn: ({ ownerType, ownerId, linkId }) =>
        fromApi(() => linksDelete(ownerType, ownerId, linkId)),
      invalidatesTags: unlessRefused((result, args) => ownerWriteTags(args)),
    }),
  }),
})

export const {
  useGetLinksQuery,
  useCreateLinkMutation,
  useUpdateLinkMutation,
  useDeleteLinkMutation,
} = linksApi
