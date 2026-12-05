interface IconProps {
  name: string;
  className?: string;
  filled?: boolean;
}

/** Google Material Symbols icon, as used by the Stitch designs. */
export default function Icon({ name, className = '', filled = false }: IconProps) {
  return (
    <span className={`material-symbols-outlined ${filled ? 'icon-filled' : ''} ${className}`} aria-hidden="true">
      {name}
    </span>
  );
}
