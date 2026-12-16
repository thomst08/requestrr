import { GET_SETTINGS } from "../actions/LoggingActions"

export default function LoggingReducer(state = {}, action) {
  if (action.type === GET_SETTINGS) {
    return {
      enabled: action.payload.enabled,
      retentionDays: action.payload.retentionDays,
      discordLoggingEnabled: action.payload.discordLoggingEnabled,
      discordChannelId: action.payload.discordChannelId,
    };
  }

  return { ...state };
}
