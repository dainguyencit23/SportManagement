import { Link } from 'react-router-dom';
import ContextHeader from '../components/ContextHeader';
import { EmptyState } from '../components/States';

/** Placeholder for screens whose Stitch design has not been exported yet. */
export default function ComingSoonPage({ title, showBack = false }: { title: string; showBack?: boolean }) {
  const content = (
    <main className="flex-1 px-page-margin pt-gutter-lg pb-24 flex flex-col gap-gutter-lg">
      {!showBack && <h1 className="font-headline text-headline-lg text-light-on-surface">{title}</h1>}
      <EmptyState
        icon="design_services"
        title="This screen is coming soon"
        message="Its design is planned in the next Stitch batch and has not been built yet."
        action={{ label: 'Back to home', to: '/' }}
      />
      <Link to="/" className="sr-only">
        Home
      </Link>
    </main>
  );

  if (!showBack) return content;
  return (
    <div className="min-h-screen flex flex-col max-w-3xl mx-auto bg-light-surface">
      <ContextHeader title={title} />
      {content}
    </div>
  );
}
