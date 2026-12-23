import { renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, test, vi } from 'vitest';

import { usePost } from '@/api/hooks/useApi';
import { useClaim } from '@/api/hooks/useClaim';
import { SuccessResult } from '@/lib';

vi.mock('@/api/hooks/useApi', () => ({
  usePost: vi.fn(),
}));

describe('useClaim hook composition', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  test('useClaim composes the claim endpoint and forwards token and password', async () => {
    const mutateAsync = vi.fn().mockResolvedValue(
      new SuccessResult({
        status: 'Success' as const,
        message: 'Success',
        accessToken: 'access-token',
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

    const { result } = renderHook(() => useClaim());

    expect(usePost).toHaveBeenCalledWith('/auth/claim');

    await result.current.claim('link-token', 'New-Password123!');

    expect(mutateAsync).toHaveBeenCalledWith({
      data: { token: 'link-token', password: 'New-Password123!' },
    });
  });
});
