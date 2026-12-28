import {
  ElevationArea,
  ElevationEnding,
  ElevationPersonDto,
  RecordedElevationDto,
} from '@/src/services/api/wayd.schemas'
import { formatDateTime } from '@/src/components/common/wayd-grid'

/** The areas' names, to pick one by. A recorded elevation brings its own. */
export const AREA_NAMES: Record<ElevationArea, string> = {
  Roadmaps: 'Roadmaps',
  StoryMaps: 'Story Maps',
  PlanningPoker: 'Planning Poker',
  DemandManagement: 'Demand Management',
  TimeAway: 'Time Away',
}

export const personName = ({ name }: ElevationPersonDto) =>
  name == null ? 'Deleted user' : name || 'Unnamed user'

/** The areas covered, those added while it was on with when they were added. */
export const areasText = ({ areas }: RecordedElevationDto) =>
  areas
    .map(({ name, addedAt }) =>
      addedAt ? `${name} (added ${formatDateTime(addedAt)})` : name,
    )
    .join(', ')

/** How the elevation ended, naming whoever ended it early for someone else. */
export const endingText = ({
  person,
  ending,
  endedBy,
}: RecordedElevationDto): string => {
  switch (ending) {
    case ElevationEnding.RanOut:
      return 'Ran out'
    case ElevationEnding.Replaced:
      return 'Replaced by a new one'
    case ElevationEnding.EndedEarly:
      // Not "turned off": changing a role of their own ends it too.
      if (endedBy?.id === person.id) return 'Ended early by the person'
      return endedBy
        ? `Ended early by ${personName(endedBy)}`
        : 'Ended early by the system'
    default:
      return ''
  }
}
