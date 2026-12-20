'use client'

import { useGetProjectScoringContextQuery } from '@/src/store/features/ppm/project-scores-api'
import { NavigationDto, ScoreSummaryDto } from '@/src/services/api/wayd.schemas'
import { WaydTooltip } from '@/src/components/common'
import { Button, Card, Divider, Flex, Tag, Typography, theme } from 'antd'
import { FC, useState } from 'react'
import dayjs from 'dayjs'
import RecordProjectScoreForm from './record-project-score-form'
import ProjectScoreHistoryDrawer from './project-score-history-drawer'

const { Text, Title } = Typography

export interface ProjectScoreCardProps {
  projectId: string
  /** The portfolio's assigned scoring model, or undefined when scoring is not enabled. */
  scoringModel?: NavigationDto | null
  /** The project's current score summary, or undefined if not yet scored. */
  currentScore?: ScoreSummaryDto | null
  /** Whether the current user may record a score (project/portfolio/program Owner or Manager). */
  canManageProject: boolean
  /**
   * "card" renders as a standalone bordered Card (default). "section" renders
   * borderless with an inline header, for embedding inside another card such as
   * the project details sidebar.
   */
  variant?: 'card' | 'section'
}

const ProjectScoreCard: FC<ProjectScoreCardProps> = ({
  projectId,
  scoringModel,
  currentScore,
  canManageProject,
  variant = 'card',
}) => {
  const { token } = theme.useToken()

  const [openForm, setOpenForm] = useState(false)
  const [openHistory, setOpenHistory] = useState(false)

  // The model definition (criteria/scales) and re-score seed are only needed when the form opens, so
  // the context is fetched lazily rather than on every card render.
  const { data: context, isFetching: isContextLoading } =
    useGetProjectScoringContextQuery({ projectId }, { skip: !openForm })

  // Scoring isn't enabled for this project's portfolio — don't render anything.
  if (!scoringModel) {
    return null
  }

  const historyLink = currentScore && (
    <Typography.Link onClick={() => setOpenHistory(true)}>
      View history
    </Typography.Link>
  )

  const scoreButton = canManageProject && (
    <Button
      type="primary"
      size="small"
      loading={openForm && isContextLoading}
      onClick={() => setOpenForm(true)}
    >
      {currentScore ? 'Re-score' : 'Score'}
    </Button>
  )

  const body = (
    <Flex justify="space-between" align="center" gap="small" wrap>
      {currentScore ? (
        <Flex align="center" gap="small" wrap>
          <Title
            level={2}
            style={{
              margin: 0,
              color: token.colorPrimary,
              lineHeight: 1,
              whiteSpace: 'nowrap',
            }}
          >
            {currentScore.value.toFixed(2)}
          </Title>
          {currentScore.needsRescore && (
            <WaydTooltip
              trigger={['hover', 'focus']}
              title={
                currentScore.scoringModelVersion != null
                  ? `Scored with version ${currentScore.scoringModelVersion} of the scoring model; re-score it to compare with projects scored on the current version.`
                  : "Scored with a scoring model other than the portfolio's; re-score it to rank it with the portfolio's projects."
              }
            >
              {/* Focusable, and the tooltip opens on focus, so its explanation reaches keyboard users. */}
              <Tag color="warning" tabIndex={0} style={{ marginInlineEnd: 0 }}>
                Needs re-score
              </Tag>
            </WaydTooltip>
          )}
          <Flex vertical>
            <Text style={{ lineHeight: 1.2 }}>
              {currentScore.scoringModelName}
              {currentScore.scoringModelVersion != null &&
                ` v${currentScore.scoringModelVersion}`}{' '}
              · {dayjs(currentScore.scoredOn).format('MMM D, YYYY')}
            </Text>
            {currentScore.scoredBy && (
              <Text type="secondary" style={{ fontSize: 12, lineHeight: 1.2 }}>
                by {currentScore.scoredBy.name}
              </Text>
            )}
          </Flex>
        </Flex>
      ) : (
        <Text type="secondary">Not yet scored · {scoringModel.name}</Text>
      )}

      {scoreButton}
    </Flex>
  )

  return (
    <>
      {variant === 'card' ? (
        <Card size="small" title="Priority Score" extra={historyLink}>
          {body}
        </Card>
      ) : (
        <>
          <Divider size="small" />
          <Flex vertical gap="middle">
            <Flex justify="space-between" align="center">
              <Title level={5} style={{ margin: 0 }}>
                Priority Score
              </Title>
              {historyLink}
            </Flex>
            {body}
          </Flex>
        </>
      )}

      {openForm && context?.scoringModel && (
        <RecordProjectScoreForm
          projectId={projectId}
          scoringModel={context.scoringModel}
          modelArchived={context.scoringModelArchived}
          currentScore={context.currentScore}
          onFormComplete={() => setOpenForm(false)}
          onFormCancel={() => setOpenForm(false)}
        />
      )}

      <ProjectScoreHistoryDrawer
        projectId={projectId}
        open={openHistory}
        onClose={() => setOpenHistory(false)}
      />
    </>
  )
}

export default ProjectScoreCard
