import { Link } from 'react-router-dom';
import { Compass } from 'lucide-react';
import { Button } from '../components/ui/Button';

export default function NotFoundPage() {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 bg-sand-50 dark:bg-nile-950 px-4 text-center">
      <div className="flex size-16 items-center justify-center rounded-2xl bg-nile-100 dark:bg-nile-800 text-nile-700 dark:text-sand-200">
        <Compass className="size-7" />
      </div>
      <h1 className="font-display text-3xl font-extrabold text-nile-950 dark:text-sand-50">404</h1>
      <p className="max-w-sm text-sm text-nile-700/60 dark:text-sand-200/60">الصفحة اللي بتدور عليها مش موجودة أو اتنقلت مكان تاني.</p>
      <Link to="/">
        <Button>الرجوع للرئيسية</Button>
      </Link>
    </div>
  );
}
