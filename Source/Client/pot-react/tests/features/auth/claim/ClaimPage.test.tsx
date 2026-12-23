import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { useClaim } from '@/api/hooks/useClaim';
import { useCacheInvalidation } from '@/concerns';
import ClaimPage from '@/features/auth/claim/ClaimPage';
import { useAuthContext } from '@/features/auth/contexts';
import { SuccessResult } from '@/lib';

const navigateMock = vi.fn();

vi.mock('react-router', async importOriginal => {
  const actual = await importOriginal<typeof import('react-router')>();

  return {
    ...actual,
    useNavigate: () => navigateMock,
  };
});

vi.mock('@/api/hooks/useClaim', () => ({
  useClaim: vi.fn(),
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

function renderClaimPage(
  flow: 'signup' | 'password-reset' | 'invitation',
  initialPath: string,
) {
  const queryClient = new QueryClient();

  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[initialPath]}>
        <ClaimPage flow={flow} />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

async function submitPassword() {
  await userEvent.type(
    screen.getByLabelText('New Password'),
    'New-Password123!',
  );
  await userEvent.type(
    screen.getByLabelText('Confirm New Password'),
    'New-Password123!',
  );
  await userEvent.click(
    screen.getByRole('button', { name: 'Choose your password' }),
  );
}

describe('ClaimPage', () => {
  const claimMock = vi.fn();
  const loginMock = vi.fn();
  const invalidateCacheMock = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();

    vi.mocked(useClaim).mockReturnValue({
      claim: claimMock,
      isPending: false,
      mutate: vi.fn(),
      mutateAsync: vi.fn(),
      reset: vi.fn(),
      data: undefined,
    } as unknown as ReturnType<typeof useClaim>);

    vi.mocked(useAuthContext).mockReturnValue({
      accessToken: undefined,
      userInfo: null,
      isAuthenticated: false,
      isInitialized: true,
      login: loginMock,
      logout: vi.fn(),
    });

    vi.mocked(useCacheInvalidation).mockReturnValue(invalidateCacheMock);
  });

  test('renders only the password and confirmation fields and submits the token and password', async () => {
    claimMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        message: 'Success',
        accessToken: 'access-token',
      }),
    );

    renderClaimPage('signup', '/signup/claim?token=link-token');

    expect(screen.getByLabelText('New Password')).toBeInTheDocument();
    expect(screen.getByLabelText('Confirm New Password')).toBeInTheDocument();
    expect(screen.queryByLabelText('Username')).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Current Password')).not.toBeInTheDocument();

    await submitPassword();

    await waitFor(() => {
      expect(claimMock).toHaveBeenCalledWith('link-token', 'New-Password123!');
    });
  });

  test('shows the awaiting-approval message when a signup claim succeeds without signing in', async () => {
    claimMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        message: 'Success',
      }),
    );

    renderClaimPage('signup', '/signup/claim?token=link-token');

    await submitPassword();

    expect(
      await screen.findByText(
        "Your account is awaiting a platform administrator's approval. You'll receive an email when it is activated.",
      ),
    ).toBeInTheDocument();

    expect(screen.getByText('Awaiting Approval')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(loginMock).not.toHaveBeenCalled();
    expect(navigateMock).not.toHaveBeenCalled();
  });

  test('signs in and navigates home when a claim returns an access token', async () => {
    claimMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        message: 'Success',
        accessToken: 'access-token',
      }),
    );

    renderClaimPage('invitation', '/invitation/claim?token=link-token');

    await submitPassword();

    await waitFor(() => {
      expect(loginMock).toHaveBeenCalledWith('access-token');
      expect(invalidateCacheMock).toHaveBeenCalledWith(['me']);
      expect(navigateMock).toHaveBeenCalledWith('/');
    });
  });

  test('shows the per-flow invalid message when the link has no token', () => {
    renderClaimPage('signup', '/signup/claim');

    expect(screen.getByText('Link Not Available')).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent(
      'This link is no longer valid. Request a new sign-up link to try again.',
    );
    expect(claimMock).not.toHaveBeenCalled();
  });

  test('shows the invitation expired message when a claim reports the link expired', async () => {
    claimMock.mockResolvedValue(
      new SuccessResult({
        status: 'Expired' as const,
        message: 'This link has expired.',
      }),
    );

    renderClaimPage('invitation', '/invitation/claim?token=link-token');

    await submitPassword();

    expect(screen.getByText('Link Not Available')).toBeInTheDocument();
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'This invitation has expired. Ask the person who invited you to send another invitation.',
    );
  });

  test('shows the username-taken message for a taken signup username', async () => {
    claimMock.mockResolvedValue(
      new SuccessResult({
        status: 'UsernameTaken' as const,
        message: 'Username is taken. Choose another name.',
      }),
    );

    renderClaimPage('signup', '/signup/claim?token=link-token');

    await submitPassword();

    expect(screen.getByText('Username Taken')).toBeInTheDocument();
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Username is taken. Choose another name.',
    );
  });

  test('sends no referrer while the claim page is mounted', () => {
    renderClaimPage('signup', '/signup/claim?token=link-token');

    const referrerMeta = document.querySelector('meta[name="referrer"]');

    expect(referrerMeta).not.toBeNull();
    expect(referrerMeta!.getAttribute('content')).toBe('no-referrer');
  });
});
