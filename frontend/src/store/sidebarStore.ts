import { create } from 'zustand';

const COLLAPSED_KEY = 'gam3eya.sidebarCollapsed';

function getInitialCollapsed(): boolean {
  return localStorage.getItem(COLLAPSED_KEY) === '1';
}

interface SidebarState {
  /** Desktop-only "mini rail" mode - unrelated to the mobile off-canvas
   * drawer (see AppLayout's mobileOpen), which always shows the full
   * width sidebar regardless of this flag. */
  collapsed: boolean;
  setCollapsed: (collapsed: boolean) => void;
  toggleCollapsed: () => void;
}

export const useSidebarStore = create<SidebarState>((set, get) => ({
  // Read once at module load (mirrors useThemeStore) so desktop renders
  // in the right width from the very first paint instead of flashing
  // expanded-then-collapsed.
  collapsed: getInitialCollapsed(),
  setCollapsed: (collapsed) => {
    localStorage.setItem(COLLAPSED_KEY, collapsed ? '1' : '0');
    set({ collapsed });
  },
  toggleCollapsed: () => {
    get().setCollapsed(!get().collapsed);
  },
}));
