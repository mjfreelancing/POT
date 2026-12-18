import { beforeEach, describe, expect, test } from 'vitest';

import {
  clearSessionEndExpected,
  clearSessionNotice,
  markSessionEndExpected,
  readSessionNotice,
  setSessionNotice,
  takeSessionEndExpected,
} from '@/features/auth/sessionNotice';

describe('session notice', () => {
  beforeEach(() => {
    sessionStorage.clear();
  });

  test('reads the recorded message without clearing it', () => {
    setSessionNotice('Your account has been deleted.');

    expect(readSessionNotice()).toBe('Your account has been deleted.');
    expect(readSessionNotice()).toBe('Your account has been deleted.');
  });

  test('clears the recorded message once the person has signed in', () => {
    setSessionNotice('Your account has been deleted.');

    clearSessionNotice();

    expect(readSessionNotice()).toBeUndefined();
  });

  test('returns undefined when nothing was recorded', () => {
    expect(readSessionNotice()).toBeUndefined();
  });

  test('suppresses exactly one sign-out after the end is marked expected', () => {
    markSessionEndExpected();

    expect(takeSessionEndExpected()).toBe(true);
    expect(takeSessionEndExpected()).toBe(false);
  });

  test('clears the expected-end mark', () => {
    markSessionEndExpected();

    clearSessionEndExpected();

    expect(takeSessionEndExpected()).toBe(false);
  });
});
