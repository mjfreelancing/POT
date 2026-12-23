import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { AuthenticationError, UnexpectedError } from '@/api/errors/apiErrors';
import { useRequestPasswordReset, useRequestSignup } from '@/api/hooks';
import { useLogin } from '@/api/hooks/useAuth';
import { useCacheInvalidation } from '@/concerns';
import { useAuthContext } from '@/features/auth/contexts';
import LoginPage from '@/features/auth/LoginPage';
import {
  markSessionEndExpected,
  readSessionNotice,
  setSessionNotice,
  takeSessionEndExpected,
} from '@/features/auth/sessionNotice';
import { FailResult, SuccessResult } from '@/lib';

const navigateMock = vi.fn();

vi.mock('react-router', async importOriginal => {
  const actual = await importOriginal<typeof import('react-router')>();

  return {
    ...actual,
    useNavigate: () => navigateMock,
  };
});

vi.mock('@/api/hooks/useAuth', () => ({
  useLogin: vi.fn(),
}));

vi.mock('@/api/hooks', () => ({
  useRequestSignup: vi.fn(),
  useRequestPasswordReset: vi.fn(),
}));

vi.mock('@/features/auth/contexts', () => ({
  useAuthContext: vi.fn(),
}));

vi.mock('@/concerns', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
  },
  useCacheInvalidation: vi.fn(),
}));

function renderLoginPage() {
  const queryClient = new QueryClient();

  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>
        <LoginPage />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe('LoginPage', () => {
  const loginMock = vi.fn();
  const mutateAsyncMock = vi.fn();
  const invalidateCacheMock = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    sessionStorage.clear();

    vi.mocked(useAuthContext).mockReturnValue({
      accessToken: undefined,
      userInfo: null,
      isAuthenticated: false,
      isInitialized: true,
      login: loginMock,
      logout: vi.fn(),
    });

    vi.mocked(useLogin).mockReturnValue({
      mutateAsync: mutateAsyncMock,
      isPending: false,
      data: undefined,
      mutate: vi.fn(),
      reset: vi.fn(),
    } as unknown as ReturnType<typeof useLogin>);

    vi.mocked(useRequestSignup).mockReturnValue({
      sendSignup: vi.fn(),
      isPending: false,
      mutate: vi.fn(),
      mutateAsync: vi.fn(),
      reset: vi.fn(),
      data: undefined,
    } as unknown as ReturnType<typeof useRequestSignup>);

    vi.mocked(useRequestPasswordReset).mockReturnValue({
      sendPasswordReset: vi.fn(),
      isPending: false,
      mutate: vi.fn(),
      mutateAsync: vi.fn(),
      reset: vi.fn(),
      data: undefined,
    } as unknown as ReturnType<typeof useRequestPasswordReset>);

    vi.mocked(useCacheInvalidation).mockReturnValue(invalidateCacheMock);
  });

  test('renders login page with real form content', () => {
    renderLoginPage();

    expect(screen.getByText('Login to your account')).toBeInTheDocument();
    expect(screen.getByLabelText('Username')).toBeInTheDocument();
    expect(screen.getByLabelText('Password')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Login' })).toBeDisabled();
  });

  test('shows the notice recorded for the session that just ended', () => {
    setSessionNotice('Your account has been deleted.');

    renderLoginPage();

    expect(screen.getByRole('status')).toHaveTextContent(
      'Your account has been deleted.',
    );
  });

  test('shows no notice when none was recorded', () => {
    renderLoginPage();

    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  test('clears the recorded notice when the person signs in', async () => {
    setSessionNotice('Your session ended. Sign in again to continue.');

    mutateAsyncMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        accessToken: 'access-token-123',
      }),
    );

    renderLoginPage();

    expect(screen.getByRole('status')).toHaveTextContent(
      'Your session ended. Sign in again to continue.',
    );

    await userEvent.type(screen.getByLabelText('Username'), 'malcolm');
    await userEvent.type(screen.getByLabelText('Password'), 'Secret123!');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    await waitFor(() => {
      expect(loginMock).toHaveBeenCalledWith('access-token-123');
    });

    expect(readSessionNotice()).toBeUndefined();
  });

  test('clears the expected-end mark when the person signs in', async () => {
    markSessionEndExpected();

    mutateAsyncMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        accessToken: 'access-token-123',
      }),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), 'malcolm');
    await userEvent.type(screen.getByLabelText('Password'), 'Secret123!');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    await waitFor(() => {
      expect(loginMock).toHaveBeenCalledWith('access-token-123');
    });

    expect(takeSessionEndExpected()).toBe(false);
  });

  test('submitting valid credentials triggers success flow and navigation', async () => {
    mutateAsyncMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        accessToken: 'access-token-123',
      }),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), '  malcolm  ');
    await userEvent.type(screen.getByLabelText('Password'), 'Secret123!');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    await waitFor(() => {
      expect(mutateAsyncMock).toHaveBeenCalledTimes(1);
    });

    expect(mutateAsyncMock).toHaveBeenCalledWith(
      expect.objectContaining({
        data: {
          username: 'malcolm',
          password: 'Secret123!',
        },
        timeoutMs: 120000,
      }),
    );

    await waitFor(() => {
      expect(loginMock).toHaveBeenCalledWith('access-token-123');
      expect(invalidateCacheMock).toHaveBeenCalledWith(['me']);
      expect(navigateMock).toHaveBeenCalledWith('/');
    });
  });

  test('shows approval message and does not navigate when account is pending approval', async () => {
    mutateAsyncMock.mockResolvedValue(
      new SuccessResult({
        status: 'Approval' as const,
        message: 'Your account is pending approval.',
      }),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), 'pending.user');
    await userEvent.type(screen.getByLabelText('Password'), 'Secret123!');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    expect(
      await screen.findByText('Account Pending Approval'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Your account is pending approval.'),
    ).toBeInTheDocument();

    expect(loginMock).not.toHaveBeenCalled();
    expect(invalidateCacheMock).not.toHaveBeenCalled();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  test('shows the invitation-link message for a passwordless account with a live invitation', async () => {
    mutateAsyncMock.mockResolvedValue(
      new SuccessResult({
        status: 'InvitationLink' as const,
        message:
          'This account has no password yet. Use the link from your invitation email to choose your password and sign in.',
      }),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), 'invited.user');
    await userEvent.type(screen.getByLabelText('Password'), 'Secret123!');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    expect(
      await screen.findByText('Use Your Invitation Link'),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        'This account has no password yet. Use the link from your invitation email to choose your password and sign in.',
      ),
    ).toBeInTheDocument();

    expect(loginMock).not.toHaveBeenCalled();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  test('shows the invitation-lapsed message for a passwordless account with no live invitation', async () => {
    mutateAsyncMock.mockResolvedValue(
      new SuccessResult({
        status: 'InvitationExpired' as const,
        message:
          'Your invitation has lapsed. Ask the person who invited you to send a new invitation.',
      }),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), 'expired.user');
    await userEvent.type(screen.getByLabelText('Password'), 'Secret123!');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    expect(await screen.findByText('Invitation Lapsed')).toBeInTheDocument();
    expect(
      screen.getByText(
        'Your invitation has lapsed. Ask the person who invited you to send a new invitation.',
      ),
    ).toBeInTheDocument();

    expect(loginMock).not.toHaveBeenCalled();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  test('shows authentication error in the form for authentication failures', async () => {
    mutateAsyncMock.mockResolvedValue(
      new FailResult(new AuthenticationError('Invalid username or password')),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), 'bad.user');
    await userEvent.type(screen.getByLabelText('Password'), 'wrong-pass');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    expect(
      await screen.findByText('Invalid username or password'),
    ).toBeInTheDocument();

    expect(navigateMock).not.toHaveBeenCalled();
  });

  test('shows and dismisses error sheet for non-authentication failures', async () => {
    mutateAsyncMock.mockResolvedValue(
      new FailResult(new UnexpectedError('Something went wrong')),
    );

    renderLoginPage();

    await userEvent.type(screen.getByLabelText('Username'), 'good.user');
    await userEvent.type(screen.getByLabelText('Password'), 'valid-pass');
    await userEvent.click(screen.getByRole('button', { name: 'Login' }));

    expect(await screen.findByText('Unexpected Error')).toBeInTheDocument();
    expect(screen.getByText('Something went wrong')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Dismiss' }));

    await waitFor(() => {
      expect(screen.queryByText('Unexpected Error')).not.toBeInTheDocument();
    });
  });

  test('swaps the login card for the sign-up panel and back', async () => {
    renderLoginPage();

    await userEvent.click(screen.getByRole('button', { name: 'Sign up' }));

    expect(await screen.findByText('Create Account')).toBeInTheDocument();
    expect(screen.queryByText('Login to your account')).not.toBeInTheDocument();

    await userEvent.click(
      screen.getByRole('button', { name: 'Back to login' }),
    );

    expect(await screen.findByText('Login to your account')).toBeInTheDocument();
  });

  test('swaps the login card for the password-reset panel and back', async () => {
    renderLoginPage();

    await userEvent.click(
      screen.getByRole('button', { name: 'Forgot your password?' }),
    );

    expect(await screen.findByText('Reset Password')).toBeInTheDocument();
    expect(screen.queryByText('Login to your account')).not.toBeInTheDocument();

    await userEvent.click(
      screen.getByRole('button', { name: 'Back to login' }),
    );

    expect(await screen.findByText('Login to your account')).toBeInTheDocument();
  });
});
