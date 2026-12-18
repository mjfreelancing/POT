import { render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { AuthenticationError } from '@/api/errors/apiErrors';
import { refreshAccessToken } from '@/api/services/authService';
import {
  AccessTokenProvider,
  useAccessToken,
} from '@/features/auth/contexts/AccessTokenContext';
import {
  markSessionEndExpected,
  readSessionNotice,
  SESSION_ENDED_NOTICE,
} from '@/features/auth/sessionNotice';
import { FailResult } from '@/lib';
import { useUserStore } from '@/stores';

import { createUser } from '../../../shared/factories/userFactory';

vi.mock('@/api/services/authService', () => ({
  refreshAccessToken: vi.fn(),
}));

vi.mock('@/concerns', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
  },
  tokenProvider: {
    setAccessToken: vi.fn(),
  },
}));

const signedInUser = createUser({ username: 'maria' });

function Probe() {
  const { isInitialized } = useAccessToken();

  return <div>{isInitialized ? 'initialized' : 'loading'}</div>;
}

function renderProvider() {
  return render(
    <AccessTokenProvider>
      <Probe />
    </AccessTokenProvider>,
  );
}

describe('AccessTokenContext', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    sessionStorage.clear();
    useUserStore.setState({ userInfo: null });
  });

  test('records the sign-in notice when the load-time refresh fails while a signed-in person is held', async () => {
    vi.mocked(refreshAccessToken).mockResolvedValue(
      new FailResult(new AuthenticationError('Token refresh failed')),
    );

    useUserStore.setState({ userInfo: signedInUser });

    renderProvider();

    expect(await screen.findByText('initialized')).toBeInTheDocument();

    expect(useUserStore.getState().userInfo).toBeNull();
    expect(readSessionNotice()).toBe(SESSION_ENDED_NOTICE);
  });

  test('records no notice when the load-time refresh fails with no signed-in person held', async () => {
    vi.mocked(refreshAccessToken).mockResolvedValue(
      new FailResult(new AuthenticationError('Token refresh failed')),
    );

    renderProvider();

    expect(await screen.findByText('initialized')).toBeInTheDocument();

    expect(readSessionNotice()).toBeUndefined();
  });

  test('records no notice when the load-time end was expected', async () => {
    vi.mocked(refreshAccessToken).mockResolvedValue(
      new FailResult(new AuthenticationError('Token refresh failed')),
    );

    useUserStore.setState({ userInfo: signedInUser });
    markSessionEndExpected();

    renderProvider();

    expect(await screen.findByText('initialized')).toBeInTheDocument();

    expect(useUserStore.getState().userInfo).toBeNull();
    expect(readSessionNotice()).toBeUndefined();
  });
});
