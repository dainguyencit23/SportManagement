import { useEffect, useRef, useState, type ClipboardEvent, type FormEvent, type KeyboardEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { authApi } from '../../api/endpoints';
import { FormAlert, TextField, passwordProblem, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';

/** The backend keeps a reset code for 10 minutes (AuthService.ResetCodeMinutes). */
const CODE_LIFETIME_SECONDS = 10 * 60;
const STEPS = ['Email', '6-digit code', 'New password'];
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

type Step = 1 | 2 | 3 | 4;

/** Stitch screen "forgot_password": email → 6-digit code → new password → done. */
export default function ForgotPasswordPage() {
  const [step, setStep] = useState<Step>(1);
  const [email, setEmail] = useState('');
  const [resetToken, setResetToken] = useState('');

  return (
    <main className="min-h-screen flex flex-col items-center justify-center px-page-margin py-gutter-xl bg-light-surface">
      <div className="w-full max-w-md flex flex-col gap-gutter-lg">
        <div className="flex flex-col items-center text-center gap-gutter-sm">
          <span className="inline-flex items-center justify-center w-12 h-12 rounded-md bg-light-primary text-light-on-primary shadow-sm">
            <Icon name="lock_reset" className="text-headline-lg" />
          </span>
          <h1 className="font-headline text-headline-lg text-light-on-surface">Reset your password</h1>
          <p className="font-body text-body-md text-light-on-surface-variant">Follow the 3 steps to regain access to your account.</p>
        </div>

        {step < 4 && (
          <ol aria-label="Reset password steps" className="grid grid-cols-3 gap-gutter-sm">
            {STEPS.map((label, index) => {
              const number = (index + 1) as Step;
              const current = number === step;
              const done = number < step;
              return (
                <li
                  key={label}
                  aria-current={current ? 'step' : undefined}
                  className={`flex flex-col items-center gap-1 p-2 rounded bg-light-surface-container-lowest border ${
                    current || done ? 'border-light-primary' : 'border-light-surface-variant'
                  }`}
                >
                  <span
                    className={`w-6 h-6 rounded-full font-label text-label-sm flex items-center justify-center tabular-nums ${
                      current || done ? 'bg-light-primary text-light-on-primary' : 'bg-light-surface-container text-light-on-surface-variant'
                    }`}
                  >
                    {done ? <Icon name="check" className="text-body-md" /> : number}
                  </span>
                  <span className={`font-label text-label-sm ${current || done ? 'text-light-on-surface' : 'text-light-on-surface-variant'}`}>{label}</span>
                </li>
              );
            })}
          </ol>
        )}

        <section className="bg-light-surface-container-lowest rounded-md border border-light-surface-variant shadow-sm p-gutter-xl">
          {step === 1 && (
            <EmailStep
              email={email}
              onEmailChange={setEmail}
              onSent={() => setStep(2)}
            />
          )}
          {step === 2 && (
            <CodeStep
              email={email}
              onBack={() => setStep(1)}
              onVerified={(token) => {
                setResetToken(token);
                setStep(3);
              }}
            />
          )}
          {step === 3 && <NewPasswordStep resetToken={resetToken} onDone={() => setStep(4)} onExpired={() => setStep(1)} />}
          {step === 4 && <DoneStep email={email} />}
        </section>

        {step < 4 && (
          <Link to="/sign-in" className="self-center inline-flex items-center gap-1 font-label text-label-lg text-light-primary hover:underline">
            <Icon name="arrow_back" className="text-title-md" />
            Back to sign in
          </Link>
        )}
      </div>
    </main>
  );
}

function EmailStep({ email, onEmailChange, onSent }: { email: string; onEmailChange: (v: string) => void; onSent: () => void }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const valid = EMAIL_PATTERN.test(email.trim());

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    setBusy(true);
    setError(null);
    try {
      await authApi.forgotPassword(email.trim());
      onEmailChange(email.trim());
      onSent();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-gutter-md" noValidate>
      <h2 className="font-title text-title-md text-light-on-surface">Step 1: Enter your email</h2>
      <p className="font-body text-body-sm text-light-on-surface-variant">We will send a 6-digit verification code to your registered email address.</p>
      {error && <FormAlert>{error}</FormAlert>}
      <TextField label="Email" type="email" autoComplete="email" placeholder="you@example.com" value={email} onChange={(e) => onEmailChange(e.target.value)} />
      <button type="submit" disabled={!valid || busy} className={`w-full ${primaryButton}`}>
        {busy ? 'Sending…' : 'Send code'}
      </button>
    </form>
  );
}

function CodeStep({ email, onBack, onVerified }: { email: string; onBack: () => void; onVerified: (token: string) => void }) {
  const [digits, setDigits] = useState<string[]>(Array(6).fill(''));
  const [secondsLeft, setSecondsLeft] = useState(CODE_LIFETIME_SECONDS);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const inputs = useRef<(HTMLInputElement | null)[]>([]);

  useEffect(() => {
    inputs.current[0]?.focus();
  }, []);

  useEffect(() => {
    if (secondsLeft <= 0) return;
    const timer = setTimeout(() => setSecondsLeft((s) => s - 1), 1000);
    return () => clearTimeout(timer);
  }, [secondsLeft]);

  const code = digits.join('');
  const expired = secondsLeft <= 0;

  function setDigit(index: number, value: string) {
    const digit = value.replace(/\D/g, '').slice(-1);
    setDigits((current) => current.map((d, i) => (i === index ? digit : d)));
    if (digit && index < 5) inputs.current[index + 1]?.focus();
  }

  function onKeyDown(index: number, event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Backspace' && !digits[index] && index > 0) inputs.current[index - 1]?.focus();
    if (event.key === 'ArrowLeft' && index > 0) inputs.current[index - 1]?.focus();
    if (event.key === 'ArrowRight' && index < 5) inputs.current[index + 1]?.focus();
  }

  function onPaste(event: ClipboardEvent<HTMLInputElement>) {
    const pasted = event.clipboardData.getData('text').replace(/\D/g, '').slice(0, 6);
    if (!pasted) return;
    event.preventDefault();
    setDigits(Array.from({ length: 6 }, (_, i) => pasted[i] ?? ''));
    inputs.current[Math.min(pasted.length, 5)]?.focus();
  }

  async function resend() {
    setError(null);
    setNotice(null);
    try {
      await authApi.forgotPassword(email);
      setDigits(Array(6).fill(''));
      setSecondsLeft(CODE_LIFETIME_SECONDS);
      setNotice('A new code has been sent.');
      inputs.current[0]?.focus();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (code.length !== 6 || expired) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const result = await authApi.verifyPasscode(email, code);
      onVerified(result.resetToken);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const mm = String(Math.floor(Math.max(secondsLeft, 0) / 60)).padStart(2, '0');
  const ss = String(Math.max(secondsLeft, 0) % 60).padStart(2, '0');

  return (
    <form onSubmit={submit} className="flex flex-col gap-gutter-md" noValidate>
      <h2 className="font-title text-title-md text-light-on-surface">Step 2: Enter 6-digit code</h2>
      <p className="font-body text-body-sm text-light-on-surface-variant break-words">
        If <span className="font-label text-label-md text-light-on-surface">{email}</span> is registered, we sent a code to it.{' '}
        <button type="button" onClick={onBack} className="font-label text-label-md text-light-primary hover:underline">
          Change email
        </button>
      </p>
      {error && <FormAlert>{error}</FormAlert>}
      {notice && !error && <FormAlert tone="success">{notice}</FormAlert>}
      <div className="grid grid-cols-6 gap-gutter-sm" role="group" aria-label="6-digit verification code">
        {digits.map((digit, index) => (
          <input
            key={index}
            ref={(el) => {
              inputs.current[index] = el;
            }}
            type="text"
            inputMode="numeric"
            autoComplete={index === 0 ? 'one-time-code' : 'off'}
            maxLength={1}
            aria-label={`Digit ${index + 1}`}
            value={digit}
            onChange={(e) => setDigit(index, e.target.value)}
            onKeyDown={(e) => onKeyDown(index, e)}
            onPaste={onPaste}
            onFocus={(e) => e.target.select()}
            className="w-full h-12 text-center rounded border border-light-outline-variant bg-light-surface-container-lowest font-mono text-title-md text-light-on-surface tabular-nums focus:border-light-primary focus:ring-1 focus:ring-light-primary"
          />
        ))}
      </div>
      <div className="flex items-center justify-between">
        <button type="button" onClick={resend} className="font-label text-label-md text-light-primary hover:underline">
          Resend code
        </button>
        <span className={`font-body text-body-sm tabular-nums ${expired ? 'text-light-error' : 'text-light-on-surface-variant'}`}>
          {expired ? 'Code expired' : `Expires in ${mm}:${ss}`}
        </span>
      </div>
      <button type="submit" disabled={code.length !== 6 || expired || busy} className={`w-full ${primaryButton}`}>
        {busy ? 'Verifying…' : 'Verify code'}
      </button>
    </form>
  );
}

function NewPasswordStep({ resetToken, onDone, onExpired }: { resetToken: string; onDone: () => void; onExpired: () => void }) {
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const problem = password ? passwordProblem(password) : null;
  const mismatch = confirm && confirm !== password ? 'Passwords do not match.' : null;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (passwordProblem(password) || confirm !== password) return;
    setBusy(true);
    setError(null);
    try {
      await authApi.resetPassword(resetToken, password);
      onDone();
    } catch (e) {
      const status = (e as { status?: number }).status;
      if (status === 401) {
        // The reset session expired; start again from the email step.
        onExpired();
        return;
      }
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-gutter-md" noValidate>
      <h2 className="font-title text-title-md text-light-on-surface">Step 3: Set new password</h2>
      {error && <FormAlert>{error}</FormAlert>}
      <TextField
        label="New password"
        type="password"
        autoComplete="new-password"
        value={password}
        onChange={(e) => setPassword(e.target.value)}
        error={problem}
        hint="At least 8 characters, with a letter and a digit."
      />
      <TextField
        label="Confirm new password"
        type="password"
        autoComplete="new-password"
        value={confirm}
        onChange={(e) => setConfirm(e.target.value)}
        error={mismatch}
      />
      <button type="submit" disabled={busy || !!passwordProblem(password) || confirm !== password} className={`w-full ${primaryButton}`}>
        {busy ? 'Saving…' : 'Reset password'}
      </button>
    </form>
  );
}

function DoneStep({ email }: { email: string }) {
  const navigate = useNavigate();
  return (
    <div className="flex flex-col items-center text-center gap-gutter-md">
      <span className="inline-flex items-center justify-center w-14 h-14 rounded-full bg-status-green-bg text-status-green-text">
        <Icon name="check_circle" filled className="text-headline-lg" />
      </span>
      <h2 className="font-title text-title-lg text-light-on-surface">Password updated</h2>
      <p className="font-body text-body-md text-light-on-surface-variant">You can now sign in with your new password.</p>
      <button
        type="button"
        onClick={() => navigate(`/sign-in?email=${encodeURIComponent(email)}`, { replace: true })}
        className={`w-full ${primaryButton}`}
      >
        Back to sign in
      </button>
    </div>
  );
}
