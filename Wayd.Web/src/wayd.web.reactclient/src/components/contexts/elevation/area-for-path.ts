import { ElevationArea } from '@/src/services/api/wayd.schemas'

const AREA_PATHS: [string, ElevationArea][] = [
  ['/planning/roadmaps', ElevationArea.Roadmaps],
  ['/planning/story-maps', ElevationArea.StoryMaps],
  ['/planning/poker-sessions', ElevationArea.PlanningPoker],
  ['/demand-management', ElevationArea.DemandManagement],
  ['/organizations/employees', ElevationArea.TimeAway],
]

/** The area whose hidden records the page at `pathname` would show, if any. */
export const areaForPath = (pathname: string): ElevationArea | undefined =>
  AREA_PATHS.find(
    ([path]) => pathname === path || pathname.startsWith(`${path}/`),
  )?.[1]
