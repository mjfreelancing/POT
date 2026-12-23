import type { FailResultBase, Result } from '@/lib';

import { usePost } from './useApi';

type PasswordResetSendRequest = {
  username: string;
};

function useRequestPasswordReset() {
  const mutation = usePost<void, PasswordResetSendRequest>(
    '/auth/password-reset/send',
  );

  return {
    ...mutation,
    data: mutation.data as Result<void, FailResultBase>,
    sendPasswordReset: (username: string) =>
      mutation.mutateAsync({
        data: { username },
      }),
  };
}

export type { PasswordResetSendRequest };

export { useRequestPasswordReset };
