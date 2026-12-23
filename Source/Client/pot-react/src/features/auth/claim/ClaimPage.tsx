import { useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, CheckCircle2 } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router';

import { useClaim } from '@/api/hooks/useClaim';
import { Button } from '@/components/ui/button';
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { logger, useCacheInvalidation } from '@/concerns';
import { useAuthContext } from '@/features/auth/contexts';

import ClaimForm from './components/ClaimForm';
import type { ClaimCopy } from './copy';
import { CLAIM_COPY, USERNAME_TAKEN } from './copy';
import type { ClaimFields } from './schemas/claimSchema';
import type { ClaimFlow } from './types/claimTypes';

type ClaimPageProps = {
  flow: ClaimFlow;
};

type ClaimPhase =
  | { phase: 'form' }
  | { phase: 'dead-link'; message: string }
  | { phase: 'awaiting-approval' }
  | { phase: 'username-taken' };

function getHeader(phase: ClaimPhase, copy: ClaimCopy) {
  switch (phase.phase) {
    case 'form':
      return { title: copy.title, description: copy.description };
    case 'awaiting-approval':
      return { title: 'Awaiting Approval', description: '' };
    case 'dead-link':
      return { title: 'Link Not Available', description: '' };
    case 'username-taken':
      return { title: 'Username Taken', description: '' };
  }
}

function ClaimPage({ flow }: ClaimPageProps) {
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token') ?? '';
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const invalidateCache = useCacheInvalidation(queryClient);
  const { login } = useAuthContext();
  const { claim, isPending } = useClaim();
  const [phase, setPhase] = useState<ClaimPhase>(() =>
    token
      ? { phase: 'form' }
      : { phase: 'dead-link', message: CLAIM_COPY[flow].invalid },
  );
  const [submitError, setSubmitError] = useState<string | null>(null);

  const copy = CLAIM_COPY[flow];
  const header = getHeader(phase, copy);

  // The link's token is a credential, so this page never sends it as a referrer.
  useEffect(() => {
    const meta = document.createElement('meta');

    meta.name = 'referrer';
    meta.content = 'no-referrer';
    document.head.appendChild(meta);

    return () => {
      document.head.removeChild(meta);
    };
  }, []);

  const handleSubmit = async (values: ClaimFields) => {
    setSubmitError(null);

    const result = await claim(token, values.password);

    if (!result.success) {
      logger.error('ClaimPage', 'Claim request failed', result.error);
      setSubmitError(result.error.description);
      return;
    }

    const response = result.value;

    if (response.status === 'Success') {
      if (response.accessToken) {
        // A reset or invitation claim signs the person in.
        login(response.accessToken);
        invalidateCache(['me']);
        navigate('/');
        return;
      }

      setPhase({ phase: 'awaiting-approval' });
      return;
    }

    if (response.status === 'UsernameTaken') {
      setPhase({ phase: 'username-taken' });
      return;
    }

    if (response.status === 'Expired') {
      setPhase({ phase: 'dead-link', message: copy.expired });
      return;
    }

    if (response.status === 'TooManyAttempts') {
      setPhase({ phase: 'dead-link', message: copy.tooManyAttempts });
      return;
    }

    setPhase({ phase: 'dead-link', message: copy.invalid });
  };

  const goToLogin = () => {
    navigate('/login');
  };

  const renderBody = () => {
    switch (phase.phase) {
      case 'form':
        return (
          <ClaimForm
            onSubmit={handleSubmit}
            isLoading={isPending}
            submitLabel={copy.title}
            errorMessage={submitError ?? undefined}
          />
        );
      case 'dead-link':
        return (
          <ClaimMessage
            kind="warning"
            message={phase.message}
            onGoToLogin={goToLogin}
          />
        );
      case 'awaiting-approval':
        return (
          <ClaimMessage
            kind="success"
            message={copy.awaitingApproval}
            onGoToLogin={goToLogin}
          />
        );
      case 'username-taken':
        return (
          <ClaimMessage
            kind="warning"
            message={USERNAME_TAKEN}
            onGoToLogin={goToLogin}
          />
        );
      default:
        return null;
    }
  };

  return (
    <div className="flex min-h-screen w-full items-center justify-center p-6 md:p-10">
      <div className="w-full max-w-sm">
        <Card>
          <CardHeader>
            <CardTitle className="text-lg font-bold tracking-tight text-primary">
              {header.title}
            </CardTitle>
            {header.description && (
              <CardDescription>{header.description}</CardDescription>
            )}
          </CardHeader>
          <CardContent>{renderBody()}</CardContent>
        </Card>
      </div>
    </div>
  );
}

type ClaimMessageKind = 'success' | 'warning';

type ClaimMessageProps = {
  kind: ClaimMessageKind;
  message: string;
  onGoToLogin: () => void;
};

function ClaimMessage({ kind, message, onGoToLogin }: ClaimMessageProps) {
  const Icon = kind === 'success' ? CheckCircle2 : AlertTriangle;
  const iconClassName =
    kind === 'success'
      ? 'rounded-full bg-green-500/10 p-3 text-green-500'
      : 'rounded-full bg-amber-500/10 p-3 text-amber-500';
  const messageClassName =
    kind === 'success'
      ? 'text-sm text-muted-foreground max-w-sm'
      : 'text-sm text-amber-600 dark:text-amber-400 max-w-sm';

  return (
    <div className="space-y-6">
      <div className="flex flex-col items-center text-center space-y-4">
        <div className={iconClassName}>
          <Icon className="h-12 w-12" />
        </div>

        <p className={messageClassName} role={kind === 'warning' ? 'alert' : undefined}>
          {message}
        </p>
      </div>

      <Button onClick={onGoToLogin} className="w-full">
        Go to Login
      </Button>
    </div>
  );
}

export default ClaimPage;
