import { MailCheck } from 'lucide-react';

import { Button } from '@/components/ui/button';

type CheckEmailMessageProps = {
  detail: string;
  onComplete: () => void;
};

function CheckEmailMessage({ detail, onComplete }: CheckEmailMessageProps) {
  return (
    <div className="space-y-6">
      <div className="rounded-lg border border-primary/20 bg-primary/5 px-4 py-6 text-center dark:bg-primary/10">
        <div className="mb-4 flex justify-center">
          <div className="flex h-16 w-16 items-center justify-center rounded-full bg-primary/15">
            <MailCheck className="h-8 w-8 text-primary" aria-hidden="true" />
          </div>
        </div>
        <p className="whitespace-pre-line text-sm text-muted-foreground">{detail}</p>
      </div>

      <Button onClick={onComplete} className="w-full">
        Done
      </Button>
    </div>
  );
}

export default CheckEmailMessage;
