import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import useChangePassword from '@/api/hooks/useChangePassword';
import { useErrorContext } from '@/contexts';
import { takeSessionEndExpected } from '@/features/auth/sessionNotice';
import ChangePasswordForm from '@/features/userSettings/sections/changePassword/ChangePasswordForm';
import { SuccessResult } from '@/lib';

vi.mock('@/api/hooks/useChangePassword', () => ({
  default: vi.fn(),
}));

vi.mock('@/contexts', () => ({
  useErrorContext: vi.fn(),
}));

vi.mock('@/concerns', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
  },
  logoutManager: {
    logout: vi.fn(),
  },
}));

function renderForm() {
  return render(<ChangePasswordForm onDirtyChange={vi.fn()} />);
}

describe('ChangePasswordForm', () => {
  const changePasswordMock = vi.fn();
  const setErrorMock = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    sessionStorage.clear();

    vi.mocked(useErrorContext).mockReturnValue({
      error: null,
      setError: setErrorMock,
    });

    vi.mocked(useChangePassword).mockReturnValue({
      changePassword: changePasswordMock,
      isPending: false,
    } as unknown as ReturnType<typeof useChangePassword>);
  });

  test('marks the upcoming session end as expected when the password change succeeds', async () => {
    changePasswordMock.mockResolvedValue(new SuccessResult(null));

    renderForm();

    await userEvent.type(
      screen.getByLabelText('Current Password', { exact: true }),
      'Oldpass1!',
    );
    await userEvent.type(
      screen.getByLabelText('New Password', { exact: true }),
      'Newpass1!',
    );
    await userEvent.type(
      screen.getByLabelText('Confirm New Password', { exact: true }),
      'Newpass1!',
    );
    await userEvent.click(
      screen.getByRole('button', { name: 'Change Password' }),
    );

    expect(
      await screen.findByText('Password Changed Successfully', {
        exact: true,
      }),
    ).toBeInTheDocument();

    expect(takeSessionEndExpected()).toBe(true);
  });
});
