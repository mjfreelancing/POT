import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import type { AccessTokenRefreshConfig } from '@/features/auth/accessTokenRefreshTimer';
import { createAccessTokenRefreshTimer } from '@/features/auth/accessTokenRefreshTimer';
import useAuthContext, {
  AuthProvider,
} from '@/features/auth/contexts/AuthContext';
import {
  markSessionEndExpected,
  readSessionNotice,
  SESSION_ENDED_NOTICE,
} from '@/features/auth/sessionNotice';
import { useUserStore } from '@/stores';

import { createUser } from '../../../shared/factories/userFactory';

vi.mock('@/api/services/authService', () => ({
  refreshAccessToken: vi.fn(async () => ({ success: false })),
}));

vi.mock('@/api/hooks', () => ({
  useMe: () => ({ data: undefined }),
}));

vi.mock('@/api/hooks/useAuth', () => ({
  useLogout: () => ({ mutateAsync: vi.fn() }),
}));

vi.mock('@/features/auth/accessTokenRefreshTimer', () => ({
  createAccessTokenRefreshTimer: vi.fn(() => ({
    start: vi.fn(),
    stop: vi.fn(),
  })),
}));

vi.mock('@/concerns', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
  },
  logoutManager: {
    setLogoutCallback: vi.fn(),
    logout: vi.fn(),
  },
  tokenProvider: {
    setAccessToken: vi.fn(),
  },
}));

const signedInUser = createUser({ username: 'maria' });

function Probe() {
  const auth = useAuthContext();

  return (
    <>
      <div>{auth.isInitialized ? 'initialized' : 'loading'}</div>
      <button type="button" onClick={() => auth.login('token-123')}>
        Sign in
      </button>
      <button type="button" onClick={() => auth.logout()}>
        Sign out
      </button>
    </>
  );
}

function renderProvider() {
  const queryClient = new QueryClient();

  return render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <Probe />
      </AuthProvider>
    </QueryClientProvider>,
  );
}

describe('AuthContext', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    sessionStorage.clear();
    useUserStore.setState({ userInfo: null });
  });

  test('records the notice before clearing when a proactive refresh fails', async () => {
    renderProvider();

    expect(await screen.findByText('initialized')).toBeInTheDocument();

    useUserStore.setState({ userInfo: signedInUser });

    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => {
      expect(createAccessTokenRefreshTimer).toHaveBeenCalled();
    });

    const timerConfig = vi.mocked(createAccessTokenRefreshTimer).mock
      .calls[0][0] as AccessTokenRefreshConfig;

    timerConfig.onRefreshError(new Error('Refresh failed'));

    await waitFor(() => {
      expect(useUserStore.getState().userInfo).toBeNull();
    });

    expect(readSessionNotice()).toBe(SESSION_ENDED_NOTICE);
  });

  test('records no notice when the person signs out deliberately', async () => {
    renderProvider();

    expect(await screen.findByText('initialized')).toBeInTheDocument();

    useUserStore.setState({ userInfo: signedInUser });

    await userEvent.click(screen.getByRole('button', { name: 'Sign out' }));

    await waitFor(() => {
      expect(useUserStore.getState().userInfo).toBeNull();
    });

    expect(readSessionNotice()).toBeUndefined();
  });

  test('records no notice when a proactive refresh fails for an expected end', async () => {
    renderProvider();

    expect(await screen.findByText('initialized')).toBeInTheDocument();

    useUserStore.setState({ userInfo: signedInUser });

    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => {
      expect(createAccessTokenRefreshTimer).toHaveBeenCalled();
    });

    const timerConfig = vi.mocked(createAccessTokenRefreshTimer).mock
      .calls[0][0] as AccessTokenRefreshConfig;

    markSessionEndExpected();

    timerConfig.onRefreshError(new Error('Refresh failed'));

    await waitFor(() => {
      expect(useUserStore.getState().userInfo).toBeNull();
    });

    expect(readSessionNotice()).toBeUndefined();
  });
});
