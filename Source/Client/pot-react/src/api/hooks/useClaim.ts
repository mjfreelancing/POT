import type { FailResultBase, Result } from '@/lib';

import { usePost } from './useApi';

type ClaimRequest = {
  token: string;
  password: string;
};

type ClaimStatus =
  | 'Success'
  | 'Invalid'
  | 'Expired'
  | 'TooManyAttempts'
  | 'UsernameTaken';

type ClaimResponse = {
  status: ClaimStatus;
  message: string;
  retryMinutes?: number;
  accessToken?: string;
};

function useClaim() {
  const mutation = usePost<ClaimResponse, ClaimRequest>('/auth/claim');

  return {
    ...mutation,
    data: mutation.data as Result<ClaimResponse, FailResultBase>,
    claim: (token: string, password: string) =>
      mutation.mutateAsync({
        data: { token, password },
      }),
  };
}

export type { ClaimRequest, ClaimResponse, ClaimStatus };

export { useClaim };
