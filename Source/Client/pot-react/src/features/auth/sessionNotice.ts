import { buildEnvScopedKey } from '@/concerns/storage';

const storageKey = buildEnvScopedKey('session-notice');

const SESSION_ENDED_NOTICE = 'Your session ended. Sign in again to continue.';

/**
 * Records a message to show once on the login page for the session that just ended.
 *
 * The login page is reached by more than one route (this app's own redirect and the protected-route
 * redirect that follows a cleared session), so the message is held in session storage rather than in
 * navigation state that a later redirect would discard.
 */
function setSessionNotice(message: string): void {
  sessionStorage.setItem(storageKey, message);
}

/**
 * Reads the recorded message without clearing it, so a reload that lands on the sign-in screen after the
 * message was first shown — a service-worker update reload, or the proactive refresh ending the session
 * before the person looks — cannot lose it before the person sees it.
 */
function readSessionNotice(): string | undefined {
  return sessionStorage.getItem(storageKey) ?? undefined;
}

/** Clears the recorded message once the person has signed in, so it cannot reappear later. */
function clearSessionNotice(): void {
  sessionStorage.removeItem(storageKey);
}

const expectedEndStorageKey = buildEnvScopedKey('session-end-expected');

/**
 * Marks the session end this browser is about to cause as expected, so the sign-out notice is not shown
 * for it. A person changing their own password signs themselves out on purpose and is told so by the
 * change-password confirmation.
 */
function markSessionEndExpected(): void {
  sessionStorage.setItem(expectedEndStorageKey, '1');
}

/**
 * Reads and clears the expected-end mark, so it suppresses the notice for exactly one sign-out — the one
 * the browser already knows is coming.
 */
function takeSessionEndExpected(): boolean {
  const wasExpected = sessionStorage.getItem(expectedEndStorageKey) !== null;

  if (wasExpected) {
    sessionStorage.removeItem(expectedEndStorageKey);
  }

  return wasExpected;
}

/** Clears the expected-end mark once the person has signed in again. */
function clearSessionEndExpected(): void {
  sessionStorage.removeItem(expectedEndStorageKey);
}

export {
  clearSessionEndExpected,
  clearSessionNotice,
  markSessionEndExpected,
  readSessionNotice,
  SESSION_ENDED_NOTICE,
  setSessionNotice,
  takeSessionEndExpected,
};
