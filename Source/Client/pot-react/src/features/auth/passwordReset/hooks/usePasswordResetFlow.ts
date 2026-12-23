import { useCallback, useState } from 'react';

import type {
  PasswordResetData,
  PasswordResetState,
} from '../types/passwordResetTypes';

function usePasswordResetFlow() {
  const [state, setState] = useState<PasswordResetState>('username-input');
  const [data, setData] = useState<PasswordResetData>({
    username: '',
  });

  const updateUsername = useCallback((username: string) => {
    setData(prev => ({ ...prev, username }));
  }, []);

  const goToCheckEmail = useCallback(() => {
    setState('check-email');
  }, []);

  const reset = useCallback(() => {
    setState('username-input');
    setData({ username: '' });
  }, []);

  return {
    state,
    data,
    updateUsername,
    goToCheckEmail,
    reset,
  };
}

export default usePasswordResetFlow;
