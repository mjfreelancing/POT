import { renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { usePost } from '@/api/hooks/useApi';
import { useRequestSignup } from '@/api/hooks/useSignup';
import { SuccessResult } from '@/lib';

vi.mock('@/api/hooks/useApi', () => ({
  usePost: vi.fn(),
}));

describe('useSignup hook composition', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  test('useRequestSignup composes send endpoint and forwards sendSignup payload', async () => {
    const mutateAsync = vi.fn().mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        message: 'Success',
      }),
    );

    const mutationResult = {
      mutate: vi.fn(),
      mutateAsync,
      isPending: false,
      data: undefined,
    };

    vi.mocked(usePost).mockReturnValue(
      mutationResult as unknown as ReturnType<typeof usePost>,
    );

    const { result } = renderHook(() => useRequestSignup());

    expect(usePost).toHaveBeenCalledWith('/auth/signup/send');

    await result.current.sendSignup('new.user', 'new.user@example.com');

    expect(mutateAsync).toHaveBeenCalledWith({
      data: {
        username: 'new.user',
        email: 'new.user@example.com',
      },
    });
  });
});
