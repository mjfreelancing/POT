import { render, screen } from '@testing-library/react';
import { describe, expect, test, vi } from 'vitest';

import SuccessMessage from '@/features/auth/passwordReset/components/SuccessMessage';

function renderSuccessMessage() {
  return render(<SuccessMessage onComplete={vi.fn()} />);
}

describe('SuccessMessage', () => {
  test('tells the person that other devices were signed out', () => {
    renderSuccessMessage();

    expect(
      screen.getByText(
        'A temporary password has been sent to your email. Any other device signed in to your account has been signed out.',
      ),
    ).toBeInTheDocument();
  });
});
