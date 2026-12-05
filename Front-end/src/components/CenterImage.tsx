import { useState } from 'react';
import Icon from './Icon';

interface CenterImageProps {
  src?: string | null;
  alt: string;
  icon?: string;
  className?: string;
}

/** Center photo with a branded placeholder when the center has no image yet. */
export default function CenterImage({ src, alt, icon = 'stadium', className = '' }: CenterImageProps) {
  const [failed, setFailed] = useState(false);
  if (src && !failed) {
    return <img src={src} alt={alt} onError={() => setFailed(true)} className={`w-full h-full object-cover ${className}`} />;
  }
  return (
    <div
      role="img"
      aria-label={alt}
      className={`w-full h-full flex items-center justify-center bg-gradient-to-br from-light-primary-container via-light-secondary-container to-light-surface-container-low ${className}`}
    >
      <Icon name={icon} className="text-[56px] text-light-primary opacity-70" />
    </div>
  );
}
