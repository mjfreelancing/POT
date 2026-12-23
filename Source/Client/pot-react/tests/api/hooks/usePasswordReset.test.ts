import { renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { usePost } from '@/api/hooks/useApi';
import { useRequestPasswordReset } from '@/api/hooks/usePasswordReset';
import { SuccessResult } from '@/lib';

vi.mock('@/api/hooks/useApi', () => ({
  usePost: vi.fn(),
}));

describe('usePasswordReset hook composition', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  test('useRequestPasswordReset composes send endpoint and forwards sendPasswordReset payload', async () => {
    const mutateAsync = vi.fn().mockResolvedValue(new SuccessResult(undefined));

    const mutationResult = {
      mutate: vi.fn(),
      mutateAsync,
      isPending: false,
      data: undefined,
    };

    vi.mocked(usePost).mockReturnValue(
      mutationResult as unknown as ReturnType<typeof usePost>,
    );

    const { result } = renderHook(() => useRequestPasswordReset());

    expect(usePost).toHaveBeenCalledWith('/auth/password-reset/send');

    await result.current.sendPasswordReset('reset.user');

    expect(mutateAsync).toHaveBeenCalledWith({
      data: { username: 'reset.user' },
    });
  });
});
