import type { ClaimFlow } from './types/claimTypes';

type ClaimCopy = {
  title: string;
  description: string;
  invalid: string;
  expired: string;
  tooManyAttempts: string;
  awaitingApproval: string;
};

const CLAIM_COPY: Record<ClaimFlow, ClaimCopy> = {
  signup: {
    title: 'Choose your password',
    description: 'Choose a password for your account.',
    invalid:
      'This link is no longer valid. Request a new sign-up link to try again.',
    expired: 'This link has expired. Request a new sign-up link to try again.',
    tooManyAttempts:
      'Too many attempts. Request a new sign-up link to try again.',
    awaitingApproval:
      "Your account is awaiting a platform administrator's approval. You'll receive an email when it is activated.",
  },
  'password-reset': {
    title: 'Choose a new password',
    description: 'Choose a new password for your account.',
    invalid:
      'This link is no longer valid. Request a new password-reset link to try again.',
    expired:
      'This link has expired. Request a new password-reset link to try again.',
    tooManyAttempts:
      'Too many attempts. Request a new password-reset link to try again.',
    awaitingApproval: '',
  },
  invitation: {
    title: 'Choose your password',
    description: 'Choose a password to activate your account.',
    invalid:
      'This link is no longer valid. Ask the person who invited you to send another invitation.',
    expired:
      'This invitation has expired. Ask the person who invited you to send another invitation.',
    tooManyAttempts:
      'Too many attempts. Ask the person who invited you to send another invitation.',
    awaitingApproval: '',
  },
};

const USERNAME_TAKEN = 'Username is taken. Choose another name.';

export { CLAIM_COPY, USERNAME_TAKEN };
export type { ClaimCopy };
