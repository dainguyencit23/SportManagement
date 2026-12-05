import { useEffect, useState } from 'react';
import { initials } from '../lib/format';

/** Round avatar: the image when it loads, otherwise the user's initials. */
export default function Avatar({ name, url, className = 'w-16 h-16 text-title-lg' }: { name: string; url?: string | null; className?: string }) {
  const [broken, setBroken] = useState(false);
  useEffect(() => setBroken(false), [url]);
  if (url && !broken) {
    return <img src={url} alt={name} onError={() => setBroken(true)} className={`rounded-full object-cover border border-light-outline-variant shrink-0 ${className}`} />;
  }
  return (
    <span
      aria-hidden="true"
      className={`inline-flex items-center justify-center rounded-full border border-light-outline-variant bg-light-primary-container text-light-on-primary-container font-label shrink-0 ${className}`}
    >
      {initials(name)}
    </span>
  );
}
