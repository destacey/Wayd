import {
  ActivityLogDto,
  IncidentTimelineLinkAction,
  IncidentTimelineLinkKind,
} from '@/src/services/api/wayd.schemas'
import { formatEventTitle } from './activity-log-timeline'

type LinkRecordedPayload = {
  kind?: IncidentTimelineLinkKind | string
  action?: IncidentTimelineLinkAction | string
  label?: string
  fromLabel?: string
  toLabel?: string
}

/** What the web link events carry: an edit holds both ends, the others the link itself. */
type WebLinkPayload = {
  name?: string
  details?: { name?: string }
  previous?: { name?: string }
}

/** A web link event in words, naming the link; undefined for any other event, or one that names no link. */
const webLinkTitle = (activity: ActivityLogDto): string | undefined => {
  const payload = () => JSON.parse(activity.payload) as WebLinkPayload

  switch (activity.eventType) {
    case 'LinkAddedEvent': {
      const { name } = payload()
      return name && `Linked link: ${name}`
    }
    case 'LinkRemovedEvent': {
      const { name } = payload()
      return name && `Removed link: ${name}`
    }
    case 'LinkDetailsUpdatedEvent': {
      const { details, previous } = payload()
      if (!details?.name) return undefined
      return previous?.name && previous.name !== details.name
        ? `Updated link: ${previous.name} → ${details.name}`
        : `Updated link: ${details.name}`
    }
    default:
      return undefined
  }
}

const linkTargetLabel = (kind: LinkRecordedPayload['kind']) =>
  kind === IncidentTimelineLinkKind.WorkItem ||
  kind === 'workItem' ||
  kind === 'WorkItem'
    ? 'work item'
    : 'link'

/** Activity line for discussion feeds; names the link or work item a link event is about, from its payload. */
export const formatDiscussionActivityTitle = (
  activity: ActivityLogDto,
): string => {
  try {
    const title = webLinkTitle(activity)
    if (title) return title

    if (activity.eventType !== 'IncidentTimelineLinkRecordedEvent') {
      return formatEventTitle(activity.eventType, activity.summary)
    }

    const payload = JSON.parse(activity.payload) as LinkRecordedPayload
    const target = linkTargetLabel(payload.kind)
    const action = payload.action

    if (
      action === IncidentTimelineLinkAction.Added ||
      action === 'added' ||
      action === 'Added'
    ) {
      return `Linked ${target}: ${payload.label ?? ''}`.trim()
    }

    if (
      action === IncidentTimelineLinkAction.Removed ||
      action === 'removed' ||
      action === 'Removed'
    ) {
      return `Removed ${target}: ${payload.label ?? ''}`.trim()
    }

    if (
      action === IncidentTimelineLinkAction.Updated ||
      action === 'updated' ||
      action === 'Updated'
    ) {
      if (payload.fromLabel && payload.toLabel) {
        return `Updated ${target}: ${payload.fromLabel} → ${payload.toLabel}`
      }

      return `Updated ${target}: ${payload.label ?? ''}`.trim()
    }
  } catch {
    // Fall back to summary when payload is missing or malformed.
  }

  return formatEventTitle(activity.eventType, activity.summary)
}
