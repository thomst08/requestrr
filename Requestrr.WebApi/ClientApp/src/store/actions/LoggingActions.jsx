export const GET_SETTINGS = "logging:get_settings";

export function setSettings(settings) {
    return {
        type: GET_SETTINGS,
        payload: settings
    };
};

export function getSettings() {
    return (dispatch, getState) => {
        const state = getState();

        return fetch("../api/logs/settings", {
            method: 'GET',
            headers: {
                'Accept': 'application/json',
                'Content-Type': 'application/json',
                'Authorization': `Bearer ${state.user.token}`
            }
        })
            .then(data => data.json())
            .then(data => {
                return dispatch(setSettings(data));
            });
    };
};

export function saveSettings(saveModel) {
    return (dispatch, getState) => {
        const state = getState();

        return fetch("../api/logs/settings", {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'Accept': 'application/json',
                'Authorization': `Bearer ${state.user.token}`
            },
            body: JSON.stringify({
                'Enabled': saveModel.enabled,
                'RetentionDays': Number(saveModel.retentionDays),
                'DiscordLoggingEnabled': saveModel.discordLoggingEnabled,
                'DiscordChannelId': saveModel.discordChannelId
            })
        })
            .then(data => data.json())
            .then(data => {
                if (data.ok) {
                    dispatch(setSettings({
                        enabled: saveModel.enabled,
                        retentionDays: Number(saveModel.retentionDays),
                        discordLoggingEnabled: saveModel.discordLoggingEnabled,
                        discordChannelId: saveModel.discordChannelId
                    }));
                    return { ok: true };
                }

                return { ok: false, error: data };
            });
    }
};

export function getLogs(days) {
    return (dispatch, getState) => {
        const state = getState();

        return fetch(`../api/logs?days=${days}`, {
            method: 'GET',
            headers: {
                'Accept': 'application/json',
                'Content-Type': 'application/json',
                'Authorization': `Bearer ${state.user.token}`
            }
        })
            .then(data => {
                if (data.status !== 200)
                    return { ok: false, error: "An error occurred while loading the logs." };

                return data.json().then(logs => ({ ok: true, logs: logs }));
            });
    };
};

export function getLogStats(days) {
    return (dispatch, getState) => {
        const state = getState();

        return fetch(`../api/logs/stats?days=${days}`, {
            method: 'GET',
            headers: {
                'Accept': 'application/json',
                'Content-Type': 'application/json',
                'Authorization': `Bearer ${state.user.token}`
            }
        })
            .then(data => {
                if (data.status !== 200)
                    return { ok: false, error: "An error occurred while loading the log statistics." };

                return data.json().then(stats => ({ ok: true, stats: stats }));
            });
    };
};
