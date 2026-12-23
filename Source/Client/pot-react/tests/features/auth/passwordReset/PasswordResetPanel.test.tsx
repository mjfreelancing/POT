import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { useRequestPasswordReset } from '@/api/hooks';
import PasswordResetPanel from '@/features/auth/passwordReset/PasswordResetPanel';
import { SuccessResult } from '@/lib';

vi.mock('@/api/hooks', () => ({
  useRequestPasswordReset: vi.fn(),
}));

vi.mock('@/concerns', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
  },
}));

function renderPasswordResetPanel() {
  return render(
    <PasswordResetPanel onBack={vi.fn()} onError={vi.fn()} />,
  );
}

describe('PasswordResetPanel', () => {
  const sendPasswordResetMock = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();

    vi.mocked(useRequestPasswordReset).mockReturnValue({
      sendPasswordReset: sendPasswordResetMock,
      isPending: false,
      mutate: vi.fn(),
      mutateAsync: vi.fn(),
      reset: vi.fn(),
      data: undefined,
    } as unknown as ReturnType<typeof useRequestPasswordReset>);
  });

  test('switches to check-your-email guidance with no code entry or start-over', async () => {
    sendPasswordResetMock.mockResolvedValue(new SuccessResult(undefined));

    renderPasswordResetPanel();

    await userEvent.type(screen.getByLabelText('Username'), 'reset.user');
    await userEvent.click(
      screen.getByRole('button', { name: 'Send Reset Link' }),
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
