import { bridge } from '../bridge/bridge'
import type { FeatureFlags } from '../bridge/messages'
import { useFeatureFlagStore } from '../store/featureFlagStore'

export const receiveFeatureFlags = (flags: FeatureFlags): void => useFeatureFlagStore.getState().setFlags(flags)

export const saveFeatureFlags = (patch: FeatureFlags): void => bridge.send({ type: 'featureFlags.save', flags: { ...useFeatureFlagStore.getState().flags, ...patch } })
