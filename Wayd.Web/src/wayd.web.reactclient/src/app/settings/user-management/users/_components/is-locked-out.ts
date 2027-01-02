import type { UserDetailsDto } from '@/src/services/api/wayd.schemas'

/** Whether the account is locked at this moment; a `lockoutEnd` in the past no longer locks it. */
export const isLockedOut = ({
  lockoutEnd,
}: Pick<UserDetailsDto, 'lockoutEnd'>): boolean =>
  !!lockoutEnd && new Date(lockoutEnd) > new Date()
