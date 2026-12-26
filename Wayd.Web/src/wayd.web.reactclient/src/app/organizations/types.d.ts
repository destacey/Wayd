import type { Dayjs } from 'dayjs'
import {
  TeamNavigationDto,
  TeamOwnerDto,
} from '@/src/services/api/wayd.schemas'

export interface TeamListItem extends TeamNavigationDto {
  code?: string
  isActive?: boolean
  teamOfTeams?: TeamNavigationDto | undefined
  /** Absent while the business organizations feature is off. */
  owner?: TeamOwnerDto | null
}

export interface CreateTeamFormValues {
  type: TeamTypeName
  name: string
  code: string
  description: string
  activeDate: Dayjs
  ownerOrganizationId?: string
  /** The active date when left blank. */
  ownerStartsOn?: Dayjs | null
}

export interface EditTeamFormValues {
  id: string
  key: number
  name: string
  code: string
  description: string
  type?: TeamTypeName
}

export type TeamTypeName = 'Team' | 'Team of Teams'
