import type { ReactNode } from 'react';
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
} from 'react';

import { useMe } from '@/api/hooks';
import { useLogout } from '@/api/hooks/useAuth';
import { logger, logoutManager } from '@/concerns';
import type { User } from '@/data/user';
import {
  SESSION_ENDED_NOTICE,
  setSessionNotice,
  takeSessionEndExpected,
} from '@/features/auth/sessionNotice';
import type { DisplayError } from '@/lib';
import { useUserStore } from '@/stores';

import type { AccessTokenRefreshHandle } from '../accessTokenRefreshTimer';
import { createAccessTokenRefreshTimer } from '../accessTokenRefreshTimer';
import useClearSession from '../hooks/useClearSession';
import { AccessTokenProvider, useAccessToken } from './AccessTokenContext';

// Feature layer of auth system - builds on AccessTokenContext to provide:
// 1. Full authentication state with user info
// 2. Permission management
// 3. Automatic token refresh
// 4. Login/logout operations
type AuthContextType = {
  accessToken: string | undefined;
  userInfo: User | null;
  isAuthenticated: boolean;
  isInitialized: boolean;
  login: (accessToken: string) => void;
  logout: (reason?: string) => void;
  error?: DisplayError;
};

const AuthContext = createContext<AuthContextType | undefined>(undefined);

// Split into separate component to ensure AccessTokenProvider is mounted before
// attempting to use tokens or start the auth flow
function AuthProviderContent({ children }: { children: ReactNode }) {
  // Only fetch user info if we have access token
  const { data: userInfo } = useMe();
  const userStore = useUserStore();
  const { accessToken, setAccessToken, isInitialized } = useAccessToken();
  const logoutMutation = useLogout();
  const clearSession = useClearSession();
  const prevUserInfoRef = useRef<typeof userInfo>(undefined);

  // Update permission store when userInfo changes
  useEffect(() => {
    // Only update if userInfo has actually changed and is successful
    if (userInfo?.success && userInfo !== prevUserInfoRef.current) {
      // Ensure we have valid user info before updating permissions
      const userDetails = userInfo.value;

      if (userDetails) {
        userStore.setUserInfo(userDetails);
        prevUserInfoRef.current = userInfo;
      } else {
        // If we don't have a valid user, clear permissions
        userStore.clearUserInfo();
      }
    }
  }, [userInfo, userStore]);

  // Login: store access token
  const login = useCallback(
    (token: string) => {
      logger.info('Auth', 'User logged in');

      setAccessToken(token);
    },
    [setAccessToken],
  );

  // Logout: remove tokens and clear permissions
  const logout = useCallback(
    (reason?: string) => {
      logger.info('Auth', 'User logged out');

      // Revoke the server session without waiting for it, so the local sign-out is immediate and the
      // page the person is leaving never shows a "token refresh failed" error before the sign-in screen.
      // The call is made before clearSession so the in-flight request still carries the access token.
      const serverLogout = logoutMutation.mutateAsync({});

      if (reason && !takeSessionEndExpected()) {
        setSessionNotice(SESSION_ENDED_NOTICE);
      }

      clearSession();

      Promise.resolve(serverLogout).catch(error => {
        logger.error('Auth', 'Error while logging out from the server', error);
      });
    },
    [clearSession, logoutMutation],
  );

  // Register logout callback with the logout manager
  useEffect(() => {
    logoutManager.setLogoutCallback(logout);
  }, [logout]);

  // isAuthenticated: true if access token exists
  const isAuthenticated = Boolean(accessToken);

  // Proactive token refresh system:
  // 1. Calculates optimal refresh time before token expires
  // 2. Ensures only one refresh timer runs at a time
  // 3. Cleans up on unmount or token changes
  const refreshTimerRef = useRef<AccessTokenRefreshHandle | undefined>(
    undefined,
  );

  // Setup refresh timer when access token changes
  // Critical: This must run after AccessTokenContext is mounted and token is loaded
  useEffect(() => {
    if (accessToken) {
      refreshTimerRef.current = createAccessTokenRefreshTimer({
        currentAccessToken: accessToken,
        onRefreshSuccess: login,
        onRefreshError: () => logout('session-ended'),
      });

      refreshTimerRef.current.start();
    }

    return () => {
      refreshTimerRef.current?.stop();
    };
  }, [accessToken, login, logout]);

  // Memoize context value
  const value = useMemo(
    () => ({
      accessToken,
      userInfo: userStore.userInfo,
      isAuthenticated,
      isInitialized,
      login,
      logout,
    }),
    [
      accessToken,
      userStore.userInfo,
      isAuthenticated,
      isInitialized,
      login,
      logout,
    ],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

function AuthProvider({ children }: { children: ReactNode }) {
  return (
    <AccessTokenProvider>
      <AuthProviderContent>{children}</AuthProviderContent>
    </AccessTokenProvider>
  );
}

function useAuthContext() {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider');
  }

  return context;
}

export { AuthProvider };
export type { AuthContextType };
export default useAuthContext;
