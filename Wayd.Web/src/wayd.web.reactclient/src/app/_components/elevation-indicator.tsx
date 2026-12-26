'use client'

import { UnlockOutlined } from '@ant-design/icons'
import { Button, Flex, Grid, Popover, Typography } from 'antd'
import { useEffect, useState } from 'react'
import useElevation from '@/src/components/contexts/elevation'
import { useMessage } from '@/src/components/contexts/messaging'
import type {
  ActiveElevationDto,
  ElevationAreaDto,
} from '@/src/services/api/wayd.schemas'
import { useEndElevationMutation } from '@/src/store/features/user-management/elevation-api'
import { instantTime } from '@/src/utils/instant'

const { Text } = Typography
const { useBreakpoint } = Grid

const MINUTE_MS = 60_000

/** Time left rounded up to the minute, so it never reads "0m" while on. */
export const timeLeftText = (msLeft: number): string => {
  const minutes = Math.max(1, Math.ceil(msLeft / MINUTE_MS))
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest}m`
  return rest === 0 ? `${hours}h` : `${hours}h ${rest}m`
}

/**
 * Shows in the header, on every page, that the user's admin access is on: what
 * it covers and how long is left, with the ways to add to it and end it.
 */
const ElevationIndicator = () => {
  const { active, availableAreas, openElevation } = useElevation()

  if (!active) return null
  return (
    <ActiveElevation
      active={active}
      availableAreas={availableAreas}
      onAddAreas={openElevation}
    />
  )
}

interface ActiveElevationProps {
  active: ActiveElevationDto
  availableAreas: ElevationAreaDto[]
  onAddAreas: () => void
}

const ActiveElevation = ({
  active,
  availableAreas,
  onAddAreas,
}: ActiveElevationProps) => {
  const messageApi = useMessage()
  const screens = useBreakpoint()
  const [open, setOpen] = useState(false)
  const [now, setNow] = useState(() => Date.now())
  const [endElevation, { isLoading: isEnding }] = useEndElevationMutation()

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), MINUTE_MS / 4)
    return () => clearInterval(timer)
  }, [])

  const timeLeft = timeLeftText(instantTime(active.endsAt) - now)
  const areaNames = availableAreas
    .filter((area) => active.areas.includes(area.code))
    .map((area) => area.name)

  const handleEnd = async () => {
    try {
      await endElevation().unwrap()
      messageApi.success('Admin access is off.')
    } catch {
      messageApi.error(
        'An error occurred while turning off admin access. Please try again.',
      )
    }
  }

  return (
    <Popover
      trigger="click"
      placement="bottomRight"
      title="Admin access is on"
      open={open}
      onOpenChange={setOpen}
      content={
        <Flex vertical gap={12} style={{ maxWidth: 280 }}>
          <Text>{areaNames.join(', ')}</Text>
          <Text type="secondary">
            Ends in {timeLeft}, in every browser you are signed in to.
          </Text>
          <Flex gap={8}>
            <Button
              size="small"
              type="primary"
              loading={isEnding}
              onClick={handleEnd}
            >
              End Now
            </Button>
            {areaNames.length < availableAreas.length && (
              <Button
                size="small"
                onClick={() => {
                  setOpen(false)
                  onAddAreas()
                }}
              >
                Add Areas
              </Button>
            )}
          </Flex>
        </Flex>
      }
    >
      <Button
        color="orange"
        variant="solid"
        size="small"
        icon={<UnlockOutlined />}
        aria-label={`Admin access is on, ${timeLeft} left`}
        aria-haspopup="dialog"
        aria-expanded={open}
      >
        {screens.md ? `Admin access · ${timeLeft}` : timeLeft}
      </Button>
    </Popover>
  )
}

export default ElevationIndicator
