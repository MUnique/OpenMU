// <copyright file="SessionExpiryNotice.razor.js" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

// Asks for the state of the session shortly before it should end. It could have been extended meanwhile, e.g. by another tab.
const retryInterval = 15000;
const maximumInterval = 3600000;

async function request(method) {
    // The url is relative, so that it also works when the admin panel runs under a sub path.
    const response = await fetch('auth/session', { method: method, credentials: 'same-origin', cache: 'no-store' });
    if (!response.ok) {
        throw new Error(`The state of the session is unavailable (${response.status}).`);
    }

    return await response.json();
}

export function watch(component) {
    let timer = 0;
    let isDisposed = false;

    const schedule = delay => {
        clearTimeout(timer);
        if (!isDisposed) {
            timer = setTimeout(check, delay);
        }
    };

    const update = async state => {
        const untilWarning = (state.remainingSeconds - state.warningSeconds) * 1000;
        schedule(Math.min(Math.max(untilWarning, retryInterval), maximumInterval));
        await component.invokeMethodAsync('ShowStateAsync', state);
    };

    const check = async () => {
        try {
            await update(await request('GET'));
        } catch {
            // The server or the connection to it is unavailable.
            schedule(retryInterval);
        }
    };

    // The timers don't run while the computer sleeps.
    const onVisible = () => {
        if (document.visibilityState === 'visible') {
            schedule(0);
        }
    };

    document.addEventListener('visibilitychange', onVisible);
    schedule(0);
    return {
        extend: async () => {
            try {
                await update(await request('POST'));
                return true;
            } catch {
                return false;
            }
        },
        dispose: () => {
            isDisposed = true;
            clearTimeout(timer);
            document.removeEventListener('visibilitychange', onVisible);
        }
    };
}
