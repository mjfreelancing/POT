import type { AuthTokens } from '@/api/types/auth';

/**
 * Manages the logout lifecycle
 */
type LogoutManager = {
  /**
   * Sets the callback to be invoked when logout is requested
   * @param callback The function to call when logout occurs
   */
  setLogoutCallback: (callback: (reason?: string) => void) => void;

  /**
   * Triggers the logout process by calling the registered callback
   * @param reason Why the sign-out happened, present only when it was not deliberate
   */
  logout: (reason?: string) => void;
};

const AUTH_STORAGE_KEY = 'pot-auth' as const;

export type { AuthTokens, LogoutManager };
export { AUTH_STORAGE_KEY };
