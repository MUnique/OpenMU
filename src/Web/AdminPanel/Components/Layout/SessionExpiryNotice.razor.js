// <copyright file="SessionExpiryNotice.razor.js" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

// Asks for the state of the session shortly before it should end. It could have been extended meanwhile, e.g. by another tab.
const retryInterval = 15000;
const maximumInterval = 3600000;

async function request(method) {
    // The url is relative, so that it also works when the admin panel runs under a sub path.
    // Extending requires the header, which websites of another origin can't send.
    const response = await fetch('auth/session', { method: method, credentials: 'same-origin', cache: 'no-store', headers: { 'X-OpenMU-Session': '1' } });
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

    const show = async state => {
        const hasEnded = state.remainingSeconds === 0;
        if (hasEnded) {
            // Only a login in another tab changes it. It's checked when the user comes back to this one.
            clearTimeout(timer);
        } else {
            const untilWarning = (state.remainingSeconds - state.warningSeconds) * 1000;
            schedule(Math.min(Math.max(untilWarning, retryInterval), maximumInterval));
        }

        try {
            await component.invokeMethodAsync('ShowStateAsync', state);
        } catch {
            // The connection of the page is interrupted, but the state of the session is known.
            if (!hasEnded) {
                schedule(retryInterval);
            }
        }
    };

    const check = async () => {
        let state;
        try {
            state = await request('GET');
        } catch {
            // The server or the connection to it is unavailable.
            schedule(retryInterval);
            return;
        }

        await show(state);
    };

    // The timers don't run while the computer sleeps.
    const onVisible = () => {
        if (document.visibilityState === 'visible') {
            schedule(0);
        }
    };

    document.addEventListener('visibilitychange', onVisible);
    window.addEventListener('focus', onVisible);
    schedule(0);
    return {
        extend: async () => {
            let state;
            try {
                state = await request('POST');
            } catch {
                return false;
            }

            await show(state);
            return true;
        },
        dispose: () => {
            isDisposed = true;
            clearTimeout(timer);
            document.removeEventListener('visibilitychange', onVisible);
            window.removeEventListener('focus', onVisible);
        }
    };
}
