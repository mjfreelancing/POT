import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { useRequestSignup } from '@/api/hooks';
import SignupDialog from '@/features/auth/signup/SignupDialog';
import { SuccessResult } from '@/lib';

vi.mock('@/api/hooks', () => ({
  useRequestSignup: vi.fn(),
}));

vi.mock('@/concerns', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
  },
}));

function renderSignupDialog() {
  return render(<SignupDialog open onOpenChange={vi.fn()} onError={vi.fn()} />);
}

describe('SignupDialog', () => {
  const sendSignupMock = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();

    vi.mocked(useRequestSignup).mockReturnValue({
      sendSignup: sendSignupMock,
      isPending: false,
      mutate: vi.fn(),
      mutateAsync: vi.fn(),
      reset: vi.fn(),
      data: undefined,
    } as unknown as ReturnType<typeof useRequestSignup>);
  });

  test('switches to check-your-email guidance with no code entry or start-over', async () => {
    sendSignupMock.mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        message: 'Success',
      }),
    );

    renderSignupDialog();

    await userEvent.type(screen.getByLabelText('Username'), 'new.user');
    await userEvent.type(
      screen.getByLabelText('Email'),
      'new.user@example.com',
    );
    await userEvent.click(
      screen.getByRole('button', { name: 'Send Sign-up Link' }),
    );

    expect(
      await screen.findByText(
        'The link is valid for 15 minutes and can be used once.',
      ),
    ).toBeInTheDocument();

    expect(screen.queryByRole('button', { name: /Verify Code/ })).toBeNull();
    expect(screen.queryByText('VERIFICATION CODE')).toBeNull();
    expect(screen.queryByRole('button', { name: 'Start over' })).toBeNull();
  });
});
