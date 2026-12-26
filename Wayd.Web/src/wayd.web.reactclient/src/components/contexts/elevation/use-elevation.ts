import { useContext } from 'react'
import {
  ElevationContext,
  type ElevationContextType,
} from './elevation-context'

/** The signed-in user's timed admin access; see `ElevationProvider`. */
const useElevation = (): ElevationContextType => useContext(ElevationContext)

export default useElevation
