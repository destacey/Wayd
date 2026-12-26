'use client'

import {
  type OwnershipSubject,
  useGetRecordOwnerQuery,
} from '@/src/store/features/organizations/record-owners-api'
import { Button } from 'antd'
import { useState } from 'react'
import RecordOwnerForm from './record-owner-form'

export interface ChangeRecordOwnerButtonProps {
  subject: OwnershipSubject
}

/**
 * Change Owner for a record page's section header, with the dialog it opens.
 * Renders nothing unless the server says the viewer may set the owner, which
 * it answers with the owner the section shows.
 */
const ChangeRecordOwnerButton = ({ subject }: ChangeRecordOwnerButtonProps) => {
  const [isChanging, setIsChanging] = useState(false)
  const { currentData: details } = useGetRecordOwnerQuery(subject)

  if (!details?.canAssign) return null

  return (
    <>
      <Button onClick={() => setIsChanging(true)}>Change Owner</Button>
      {isChanging && (
        <RecordOwnerForm
          subject={subject}
          onFormComplete={() => setIsChanging(false)}
          onFormCancel={() => setIsChanging(false)}
        />
      )}
    </>
  )
}

export default ChangeRecordOwnerButton
