import type { FailResultBase, Result } from '@/lib';

import { usePost } from './useApi';

type SignupSendRequest = {
  username: string;
  email: string;
};

type SignupSendResponse = {
  status: 'Success' | 'UsernameTaken';
  message: string;
};

function useRequestSignup() {
  const mutation = usePost<SignupSendResponse, SignupSendRequest>(
    '/auth/signup/send',
  );

  return {
    ...mutation,
    data: mutation.data as Result<SignupSendResponse, FailResultBase>,
    sendSignup: (username: string, email: string) =>
      mutation.mutateAsync({
        data: { username, email },
      }),
  };
}

export type { SignupSendRequest, SignupSendResponse };

export { useRequestSignup };
