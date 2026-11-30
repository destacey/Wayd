'use client'

import {
  KpiHealth,
  KpiMeasurementDto,
  KpiMeasurementSource,
  KpiMeasurementState,
  KpiTrend,
} from '@/src/services/api/wayd.schemas'
import {
  ArrowDownOutlined,
  ArrowUpOutlined,
  CheckCircleOutlined,
  CloseCircleOutlined,
  ExclamationCircleOutlined,
  MinusOutlined,
} from '@ant-design/icons'
import { Tag, Tooltip } from 'antd'
import { FC } from 'react'

/**
 * A KPI's health against its target: Healthy, At Risk or Unhealthy. Nothing
 * when it has not been measured.
 */
export const KpiHealthTag: FC<{ health: KpiHealth | null | undefined }> = ({
  health,
}) => {
  if (!health) return null
  if (health === KpiHealth.Healthy)
    return (
      <Tag icon={<CheckCircleOutlined />} color="success">
        Healthy
      </Tag>
    )
  if (health === KpiHealth.AtRisk)
    return (
      <Tag icon={<ExclamationCircleOutlined />} color="warning">
        At Risk
      </Tag>
    )
  return (
    <Tag icon={<CloseCircleOutlined />} color="error">
      Unhealthy
    </Tag>
  )
}

/**
 * Whether a KPI's latest value moved the right way from the one before it.
 * Nothing when there is no earlier value to compare with.
 */
export const KpiTrendTag: FC<{ trend: KpiTrend | null | undefined }> = ({
  trend,
}) => {
  if (!trend || trend === KpiTrend.NoData) return null
  if (trend === KpiTrend.Improving)
    return (
      <Tag icon={<ArrowUpOutlined />} color="success">
        Improving
      </Tag>
    )
  if (trend === KpiTrend.Worsening)
    return (
      <Tag icon={<ArrowDownOutlined />} color="error">
        Worsening
      </Tag>
    )
  return (
    <Tag icon={<MinusOutlined />} color="default">
      Stable
    </Tag>
  )
}

/** The word a measurement's source tag shows: Manual, Provisional, Final or Corrected. */
export const measurementSourceLabel = (
  measurement: Pick<KpiMeasurementDto, 'source' | 'state'>,
) => {
  if (measurement.source === KpiMeasurementSource.Manual) return 'Manual'
  if (measurement.source === KpiMeasurementSource.Corrected) return 'Corrected'
  return measurement.state === KpiMeasurementState.Final
    ? 'Final'
    : 'Provisional'
}

/**
 * How a measurement's value came about: entered by hand, computed by Wayd and
 * still provisional or final, or computed and then corrected by a person.
 */
export const KpiMeasurementSourceTag: FC<{
  measurement: Pick<KpiMeasurementDto, 'source' | 'state'>
}> = ({ measurement }) => {
  if (measurement.source === KpiMeasurementSource.Manual)
    return (
      <Tooltip title="Entered by hand.">
        <Tag>Manual</Tag>
      </Tooltip>
    )
  if (measurement.source === KpiMeasurementSource.Corrected)
    return (
      <Tooltip title="Computed by Wayd, then corrected by a person. Reset it to go back to the computed value.">
        <Tag color="warning">Corrected</Tag>
      </Tooltip>
    )
  if (measurement.state === KpiMeasurementState.Final)
    return (
      <Tooltip title="Computed by Wayd and settled. It changes only when someone recalculates it.">
        <Tag color="success">Final</Tag>
      </Tooltip>
    )
  return (
    <Tooltip title="Computed by Wayd. It is computed again once the settle period has passed, then made final.">
      <Tag color="processing">Provisional</Tag>
    </Tooltip>
  )
}
