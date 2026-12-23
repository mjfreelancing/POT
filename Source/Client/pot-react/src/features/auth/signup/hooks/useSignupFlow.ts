import { useCallback, useState } from 'react';

import type { SignupData, SignupState } from '../types/signupTypes';

function useSignupFlow() {
  const [state, setState] = useState<SignupState>('user-input');
  const [data, setData] = useState<SignupData>({
    username: '',
    email: '',
  });

  const updateUsername = useCallback((username: string) => {
    setData(prev => ({ ...prev, username }));
  }, []);

  const updateEmail = useCallback((email: string) => {
    setData(prev => ({ ...prev, email }));
  }, []);

  const goToCheckEmail = useCallback(() => {
    setState('check-email');
  }, []);

  const reset = useCallback(() => {
    setState('user-input');
    setData({ username: '', email: '' });
  }, []);

  return {
    state,
    data,
    updateUsername,
    updateEmail,
    goToCheckEmail,
    reset,
  };
}

export default useSignupFlow;
