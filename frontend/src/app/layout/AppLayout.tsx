import { useRef, useState } from 'react';
import { Outlet } from 'react-router';
import { useDevice } from '@/shared/lib/useDevice';
import { Drawer } from './Drawer';
import { MainNav } from './MainNav';
import { Sidebar } from './Sidebar';
import { TopBar } from './TopBar';

function Content() {
  return (
    <div className="max-w-[1200px]">
      <Outlet />
    </div>
  );
}

export function AppLayout() {
  const device = useDevice();
  const [menuOpen, setMenuOpen] = useState(false);
  const menuButtonRef = useRef<HTMLButtonElement>(null);

  if (device === 'desktop') {
    return (
      <div className="flex min-h-screen bg-bg text-text">
        <aside className="w-[240px] shrink-0 border-r border-border px-5 py-7 print:hidden">
          <Sidebar />
        </aside>
        <main className="min-w-0 flex-1 px-10 pt-8 pb-12">
          <Content />
        </main>
      </div>
    );
  }

  function closeMenu() {
    setMenuOpen(false);
    menuButtonRef.current?.focus();
  }

  return (
    <div className="relative flex h-dvh flex-col overflow-hidden bg-bg text-text print:h-auto print:overflow-visible">
      <TopBar
        menuOpen={menuOpen}
        onOpenMenu={() => setMenuOpen(true)}
        menuButtonRef={menuButtonRef}
      />
      {device === 'tablet' && (
        <MainNav
          variant="tabs"
          className="shrink-0 overflow-x-auto border-b border-border px-5 print:hidden"
        />
      )}
      <main className="min-h-0 flex-1 overflow-y-auto print:overflow-visible px-4 pt-5 pb-6 md:px-8 md:pt-7 md:pb-10">
        <Content />
      </main>
      <Drawer open={menuOpen} onClose={closeMenu} />
    </div>
  );
}
