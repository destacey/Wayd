'use client'

import useAuth from '@/src/components/contexts/auth'
import { BusinessOrganizationReferenceDto } from '@/src/services/api/wayd.schemas'
import Link from 'next/link'

export interface BusinessOrganizationLinkProps {
  organization: BusinessOrganizationReferenceDto
}

/**
 * A business organization's name. It links to the organization only for a
 * viewer who can open it: a record's owner is shown to everyone who can view
 * the record.
 */
const BusinessOrganizationLink = ({
  organization,
}: BusinessOrganizationLinkProps) => {
  const { hasPermissionClaim } = useAuth()

  return hasPermissionClaim('Permissions.BusinessOrganizations.View') ? (
    <Link href={`/organizations/business-organizations/${organization.key}`}>
      {organization.name}
    </Link>
  ) : (
    organization.name
  )
}

export default BusinessOrganizationLink
